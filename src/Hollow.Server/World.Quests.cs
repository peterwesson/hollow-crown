using Hollow.Shared;

namespace Hollow.Server;

public enum QState { None, Available, Active, Ready }

public sealed partial class World
{
    // ---------- items ----------
    public void AddItem(Player p, string item, int count, bool announce)
    {
        if (!C.Items.TryGetValue(item, out var def)) return;
        p.Inventory[item] = p.Inventory.GetValueOrDefault(item) + count;
        if (announce) Notify(p, NoticeKind.Loot, count > 1 ? $"Received {def.Name} x{count}" : $"Received {def.Name}");
        if (def.Slot != "" && (def.Class == "" || def.Class == p.Class))
        {
            if (!p.Equipment.TryGetValue(def.Slot, out var cur) || Score(item) > Score(cur)) EquipInternal(p, item);
        }
        p.Dirty = true;
        QuestItemProgress(p, item);
    }
    int Score(string item) => C.Items.TryGetValue(item, out var d) ? d.Power * 3 + d.Armor * 2 + d.Hp / 5 : 0;
    void EquipInternal(Player p, string item)
    {
        var def = C.Items[item];
        if (p.Equipment.TryGetValue(def.Slot, out var old)) p.Inventory[old] = p.Inventory.GetValueOrDefault(old) + 1;
        p.Inventory[item] = p.Inventory.GetValueOrDefault(item) - 1; if (p.Inventory[item] <= 0) p.Inventory.Remove(item);
        p.Equipment[def.Slot] = item; Recalc(p);
        Notify(p, NoticeKind.Info, $"Equipped {def.Name}.");
    }
    bool RemoveItem(Player p, string item, int count)
    {
        if (p.Inventory.GetValueOrDefault(item) < count) return false;
        p.Inventory[item] -= count; if (p.Inventory[item] <= 0) p.Inventory.Remove(item); p.Dirty = true; return true;
    }
    void HandleEquip(Player p, string item)
    {
        if (!C.Items.TryGetValue(item, out var d) || d.Slot == "" || p.Inventory.GetValueOrDefault(item) < 1) return;
        if (d.Class != "" && d.Class != p.Class) { Notify(p, NoticeKind.Warning, "You can't use that."); return; }
        EquipInternal(p, item);
    }
    void HandleUseItem(Player p, string item)
    {
        if (p.Dead || !C.Items.TryGetValue(item, out var d) || p.Inventory.GetValueOrDefault(item) < 1) return;
        if (d.Type != "consumable") { if (d.Slot != "") HandleEquip(p, item); return; }
        if (Now < p.NextItem) return;
        if (Now - p.LastCombat < 0 ) return;
        if (p.Hp >= p.MaxHp) { Notify(p, NoticeKind.Warning, "You are already at full health."); return; }
        RemoveItem(p, item, 1); p.NextItem = Now + 2;
        int before = p.Hp; p.Hp = Math.Min(p.MaxHp, p.Hp + d.Heal); SendCombat(p, p, p.Hp - before, CombatKind.Heal, item);
        p.Dirty = true;
    }
    void QuestItemProgress(Player p, string item)
    {
        foreach (var (qid, _) in p.Quests)
        {
            var q = C.Quests[qid];
            for (int i = 0; i < q.Objectives.Count; i++)
                if (q.Objectives[i].Type == "collect" && q.Objectives[i].Target == item)
                {
                    int have = Math.Min(p.Inventory.GetValueOrDefault(item), q.Objectives[i].Count);
                    Notify(p, NoticeKind.Quest, $"{q.Objectives[i].Text}: {have}/{q.Objectives[i].Count}");
                    if (QuestComplete(p, qid)) Notify(p, NoticeKind.Quest, $"Objective complete: {q.Name}");
                }
        }
    }

    // ---------- quest state ----------
    public List<int> QuestProgressList(Player p, string qid)
    {
        var q = C.Quests[qid]; var prog = p.Quests[qid]; var res = new List<int>();
        for (int i = 0; i < q.Objectives.Count; i++)
        {
            var o = q.Objectives[i];
            res.Add(o.Type == "collect" ? Math.Min(p.Inventory.GetValueOrDefault(o.Target), o.Count) : Math.Min(i < prog.Count ? prog[i] : 0, o.Count));
        }
        return res;
    }
    bool QuestComplete(Player p, string qid)
    {
        var q = C.Quests[qid]; if (!p.Quests.ContainsKey(qid)) return false;
        var pr = QuestProgressList(p, qid);
        for (int i = 0; i < q.Objectives.Count; i++) if (pr[i] < q.Objectives[i].Count) return false;
        return true;
    }
    static bool IsTurnIn(QuestDef q, string npcId) => q.TurnIn == npcId || (q.TurnIn == "maren_or_edric" && (npcId == "maren" || npcId == "edric"));
    public QState QuestStateFor(Player p, string qid, string npcId)
    {
        var q = C.Quests[qid];
        if (p.Completed.Contains(qid)) return QState.None;
        if (p.Quests.ContainsKey(qid))
        {
            if (IsTurnIn(q, npcId) && QuestComplete(p, qid)) return QState.Ready;
            if (q.Giver == npcId || IsTurnIn(q, npcId) || q.Objectives.Any(o => o.Type == "talk" && o.Target == npcId)) return QState.Active;
            return QState.None;
        }
        if (q.Giver != npcId || p.Level < q.MinLevel) return QState.None;
        foreach (var r in q.Requires) if (!p.Completed.Contains(r)) return QState.None;
        return QState.Available;
    }
    bool EvalWhen(Player p, string when, string npcId)
    {
        if (when == "default") return true;
        var parts = when.Split(':'); if (parts.Length != 2 || !C.Quests.ContainsKey(parts[1])) return false;
        var st = QuestStateFor(p, parts[1], npcId);
        return parts[0] switch { "quest_available" => st == QState.Available, "quest_active" => st == QState.Active || st == QState.Ready, "quest_ready" => st == QState.Ready, _ => false };
    }

    // ---------- dialogue ----------
    void HandleInteract(Player p, int npcId)
    {
        if (p.Dead || !_ents.TryGetValue(npcId, out var e) || e is not Npc n) return;
        if (p.DistTo(n) > 7) { Notify(p, NoticeKind.Warning, "You are too far away."); return; }
        string? node = null;
        foreach (var d in n.Def.Dialogue) if (EvalWhen(p, d.When, n.DefId)) { node = d.Node; break; }
        if (node == null) return;
        p.Dialogue = new DialogueState { NpcId = n.Id, Node = node };
        SendNode(p, n);
    }
    void SendNode(Player p, Npc n, string? textOverride = null)
    {
        var node = n.Def.Nodes[p.Dialogue!.Node];
        p.Session?.Send(new DialogueOpen { NpcId = n.Id, NpcName = n.Name, NpcTitle = n.Def.Title, Text = node.Text, Options = node.Options.Select(o => o.Text).ToList() });
    }
    void CloseDialogue(Player p) { p.Dialogue = null; p.Session?.Send(new DialogueClose()); }

    void HandleDialogueChoice(Player p, int idx)
    {
        var ds = p.Dialogue; if (ds == null || !_ents.TryGetValue(ds.NpcId, out var e) || e is not Npc n) return;
        if (p.DistTo(n) > 12) { CloseDialogue(p); return; }
        if (ds.Shop) { CloseDialogue(p); return; }
        var node = n.Def.Nodes[ds.Node];
        if (idx < 0 || idx >= node.Options.Count) return;
        var opt = node.Options[idx];

        if (opt.Accept != null) AcceptQuest(p, n, opt.Accept);
        if (opt.Talk != null) TalkObjective(p, opt.Talk);
        if (opt.Complete != null && !CompleteQuest(p, n, opt.Complete, opt.Choice)) { CloseDialogue(p); return; }
        if (opt.Shop)
        {
            if (!C.Vendors.TryGetValue(n.DefId, out var stock)) { CloseDialogue(p); return; }
            ds.Shop = true;
            p.Session?.Send(new DialogueOpen { NpcId = n.Id, NpcName = n.Name, NpcTitle = n.Def.Title, Text = "What'll it be? I buy decent goods too, but not junk at junk prices.", Options = new() { "Farewell." }, Shop = stock.Select(s => new ShopEntry { Item = s, Price = C.ItemBuyPrice(s) }).ToList() });
            return;
        }
        if (opt.Next != null && n.Def.Nodes.ContainsKey(opt.Next)) { ds.Node = opt.Next; SendNode(p, n); }
        else CloseDialogue(p);
    }

    void AcceptQuest(Player p, Npc n, string qid)
    {
        if (!C.Quests.TryGetValue(qid, out var q) || QuestStateFor(p, qid, n.DefId) != QState.Available) return;
        p.Quests[qid] = q.Objectives.Select(_ => 0).ToList();
        Notify(p, NoticeKind.Quest, $"Quest accepted: {q.Name}");
        // collect objectives may already be satisfied
        foreach (var o in q.Objectives.Where(o => o.Type == "collect")) QuestItemProgress(p, o.Target);
        p.Dirty = true;
    }
    void TalkObjective(Player p, string npcDefId)
    {
        foreach (var (qid, prog) in p.Quests)
        {
            var q = C.Quests[qid];
            for (int i = 0; i < q.Objectives.Count; i++)
                if (q.Objectives[i].Type == "talk" && q.Objectives[i].Target == npcDefId && prog[i] < 1)
                { prog[i] = 1; Notify(p, NoticeKind.Quest, $"{q.Objectives[i].Text}: 1/1"); if (QuestComplete(p, qid)) Notify(p, NoticeKind.Quest, $"Objective complete: {q.Name}"); }
        }
        p.Dirty = true;
    }

    bool CompleteQuest(Player p, Npc n, string qid, string? choice)
    {
        if (!C.Quests.TryGetValue(qid, out var q) || QuestStateFor(p, qid, n.DefId) != QState.Ready) { Notify(p, NoticeKind.Warning, "That quest isn't ready to hand in."); return false; }
        QuestChoice? ch = null;
        if (q.Choices != null && (choice == null || !q.Choices.TryGetValue(choice, out ch))) return false;
        foreach (var o in q.Objectives) if (o.Type == "collect") RemoveItem(p, o.Target, o.Count);
        p.Quests.Remove(qid); p.Completed.Add(qid);
        int xp = ch?.Xp ?? q.Reward.Xp, gold = ch?.Gold ?? q.Reward.Gold;
        Notify(p, NoticeKind.Quest, $"Quest complete: {q.Name}");
        if (gold > 0) { p.Gold += gold; Notify(p, NoticeKind.Loot, $"+{gold} gold"); }
        foreach (var key in new[] { "all", p.Class })
            if (q.Reward.Items.TryGetValue(key, out var list)) foreach (var ri in list) AddItem(p, ri.Item, ri.Count, true);
        if (xp > 0) { GrantXp(p, xp); Notify(p, NoticeKind.Xp, $"+{xp} XP"); }
        if (choice != null) p.Flags.Add("orsolt_" + choice);
        p.Dirty = true; _db.SaveCharacter(p);
        return true;
    }

    // ---------- shop ----------
    void HandleBuy(Player p, string item)
    {
        if (p.Dialogue is not { Shop: true } ds || !_ents.TryGetValue(ds.NpcId, out var e) || e is not Npc n) return;
        if (!C.Vendors.TryGetValue(n.DefId, out var stock) || !stock.Contains(item)) return;
        int price = C.ItemBuyPrice(item);
        if (p.Gold < price) { Notify(p, NoticeKind.Warning, "You can't afford that."); return; }
        p.Gold -= price; AddItem(p, item, 1, true);
    }
    void HandleSell(Player p, string item)
    {
        if (p.Dialogue is not { Shop: true }) return;
        if (!C.Items.TryGetValue(item, out var d) || d.Type == "quest" || p.Inventory.GetValueOrDefault(item) < 1) return;
        int price = C.ItemSellPrice(item); RemoveItem(p, item, 1); p.Gold += price;
        Notify(p, NoticeKind.Loot, $"Sold {d.Name} for {price} gold."); p.Dirty = true;
    }

    // ---------- chat ----------
    void HandleChat(Player p, ChatSend cs)
    {
        if (Now < p.NextChat) return; p.NextChat = Now + 0.4;
        string text = new string((cs.Text ?? "").Where(c => !char.IsControl(c)).ToArray()).Trim();
        if (text.Length == 0) return; if (text.Length > Const.MaxChat) text = text[..Const.MaxChat];
        switch (cs.Channel)
        {
            case ChatChannel.Say:
                foreach (var o in _players) if (o.DistTo(p) < 35) o.Session?.Send(new ChatRecv { Channel = ChatChannel.Say, From = p.Name, Text = text }); break;
            case ChatChannel.Zone: Broadcast(new ChatRecv { Channel = ChatChannel.Zone, From = p.Name, Text = text }); break;
            case ChatChannel.Whisper:
                var to = _players.FirstOrDefault(x => x.Name.Equals(cs.To, StringComparison.OrdinalIgnoreCase));
                if (to == null) { Notify(p, NoticeKind.Warning, $"{cs.To} is not online."); break; }
                to.Session?.Send(new ChatRecv { Channel = ChatChannel.Whisper, From = p.Name, Text = text });
                p.Session?.Send(new ChatRecv { Channel = ChatChannel.Whisper, From = "To " + to.Name, Text = text }); break;
        }
    }
}
