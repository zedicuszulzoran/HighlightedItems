using System;
using System.Collections.Generic;
using System.Linq;
using Color = System.Drawing.Color;
using System.Numerics;
using System.Windows.Forms;
using ExileCore2;
using ExileCore2.PoEMemory.MemoryObjects;
using ExileCore2.Shared;
using ExileCore2.Shared.Enums;
using ExileCore2.Shared.Helpers;
using HighlightedItems.Utils;
using Hexa.NET.ImGui;
using ItemFilterLibrary;
using Element = ExileCore2.PoEMemory.Element;

namespace HighlightedItems;

public partial class HighlightedItems
{
    // Stash UI layout measured on this game version (LiveInspector):
    // StashElement[2][0][0][0][1] = tab bar; [0] = top-level tabs, [1][*] = folder sub-bars. Name label at button[0][1].
    private static readonly int[] TabBarPath = [2, 0, 0, 0, 1];
    private static readonly TimeSpan TabSwitchTimeout = TimeSpan.FromMilliseconds(800);

    // Paths/classes measured in-game: league currency = Metadata/Items/Currency/Conquerors*,
    // runes = class SoulCore, charms = class UtilityFlask. Rules do nothing until a target tab is picked.
    private static List<StashRule> DefaultStashRules() =>
    [
        // first: a unique jewel/flask should go to the unique tab, not the jewel/flask tab
        new() { Enabled = false, Name = "Unique", Query = "Rarity == ItemRarity.Unique" },
        new() { Enabled = true, Name = "League currency (Conquerors)", Query = "Path.StartsWith(\"Metadata/Items/Currency/Conquerors\")" },
        new() { Enabled = true, Name = "Currency", Query = "ClassName == \"StackableCurrency\"" },
        new() { Enabled = false, Name = "Flask", Query = "ClassName == \"LifeFlask\" || ClassName == \"ManaFlask\"" },
        new() { Enabled = false, Name = "Charm", Query = "ClassName == \"UtilityFlask\"" },
        new() { Enabled = false, Name = "Rune / Soul Core", Query = "ClassName == \"SoulCore\"" },
        new() { Enabled = false, Name = "Jewel", Query = "ClassName == \"Jewel\"" },
        new() { Enabled = false, Name = "Waystone", Query = "BaseName.Contains(\"Waystone\")" },
        // equipment: class names read from BaseItemTypes in-game
        new() { Enabled = false, Name = "Helmet", Query = "ClassName == \"Helmet\"" },
        new() { Enabled = false, Name = "Body Armour", Query = "ClassName == \"Body Armour\"" },
        new() { Enabled = false, Name = "Gloves", Query = "ClassName == \"Gloves\"" },
        new() { Enabled = false, Name = "Boots", Query = "ClassName == \"Boots\"" },
        new() { Enabled = false, Name = "Ring / Amulet", Query = "ClassName == \"Ring\" || ClassName == \"Amulet\"" },
        new() { Enabled = false, Name = "Belt", Query = "ClassName == \"Belt\"" },
        new() { Enabled = false, Name = "Shield / Focus / Quiver", Query = "ClassName == \"Buckler\" || ClassName == \"CrestShield\" || ClassName == \"Targe\" || ClassName == \"TowerShield\" || ClassName == \"Focus\" || ClassName == \"Quiver\"" },
        new() { Enabled = false, Name = "Weapon", Query = "Path.StartsWith(\"Metadata/Items/Weapons\") && ClassName != \"FishingRod\"" },
    ];

    private const int StashRulesVersion = 3;

    // Adds default rules missing by name and fills empty queries of same-named rules; user's targets/flags are kept.
    private void MigrateStashRules()
    {
        if (Settings.StashRules == null)
        {
            Settings.StashRules = DefaultStashRules();
            Settings.StashRulesVersion = StashRulesVersion;
            return;
        }

        if (Settings.StashRulesVersion >= StashRulesVersion)
            return;

        foreach (var d in DefaultStashRules())
        {
            var existing = Settings.StashRules.FirstOrDefault(r => string.Equals(r.Name?.Trim(), d.Name, StringComparison.OrdinalIgnoreCase));
            if (existing == null && d.Name == "Unique")
                Settings.StashRules.Insert(0, d);
            else if (existing == null)
                Settings.StashRules.Add(d);
            else if (string.IsNullOrWhiteSpace(existing.Query))
                existing.Query = d.Query;
        }

        Settings.StashRulesVersion = StashRulesVersion;
    }

    private QueryOrException LoadQuery(string text) =>
        _queries.GetValue(text, s =>
        {
            try
            {
                var q = ItemQuery.Load(s);
                return q.FailedToCompile ? new QueryOrException(null, new Exception(q.Error)) : new QueryOrException(q, null);
            }
            catch (Exception ex)
            {
                return new QueryOrException(null, ex);
            }
        });

    #region settings UI

    private void DrawDumpTabSetting()
    {
        var tabNames = GetServerTabNames();
        var dump = Settings.DumpTabs ?? "";
        ImGui.SetNextItemWidth(250);
        if (ImGui.InputTextWithHint("##dumptabs", "e.g. DUMP or dump1, dump2", ref dump, 256)) Settings.DumpTabs = dump;
        ImGui.SameLine(0, 2);
        ImGui.SetNextItemWidth(30);
        if (ImGui.BeginCombo("Dump tab for leftover items", "", ImGuiComboFlags.NoPreview))
        {
            foreach (var t in tabNames)
                if (ImGui.Selectable(t, DumpTabNames().Contains(t)))
                    Settings.DumpTabs = t;
            ImGui.EndCombo();
        }

        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Anything the stash buttons leave in your inventory goes here. If a tab is full the rest go to the next one. Leave it empty to turn this off.");
        foreach (var t in DumpTabNames().Where(t => tabNames.Count > 0 && !tabNames.Contains(t)))
            ImGui.TextColored(new Vector4(1, 0.7f, 0.2f, 1), $"No stash tab named \"{t}\"");
    }

    private void DrawStashRulesSettings()
    {
        if (!ImGui.CollapsingHeader("Stash sort rules"))
            return;

        ImGui.TextWrapped("Inventory items go to the first enabled rule that matches. Query = ItemFilterLibrary syntax, Target = exact stash tab name (folder tabs work).");
        var rules = Settings.StashRules;
        var tabNames = GetServerTabNames();

        for (var i = 0; i < rules.Count; i++)
        {
            var r = rules[i];
            ImGui.PushID($"stashrule{i}");
            var enabled = r.Enabled;
            if (ImGui.Checkbox("##en", ref enabled)) r.Enabled = enabled;
            ImGui.SameLine();
            var name = r.Name ?? "";
            ImGui.SetNextItemWidth(140);
            if (ImGui.InputTextWithHint("##name", "Name", ref name, 64)) r.Name = name;
            ImGui.SameLine();
            var target = r.TargetTab ?? "";
            ImGui.SetNextItemWidth(110);
            if (ImGui.InputTextWithHint("##target", "Tab name", ref target, 64)) r.TargetTab = target;
            ImGui.SameLine();
            ImGui.SetNextItemWidth(30);
            if (ImGui.BeginCombo("##tabpick", "", ImGuiComboFlags.NoPreview))
            {
                foreach (var t in tabNames)
                    if (ImGui.Selectable(t, t == r.TargetTab))
                        r.TargetTab = t;
                ImGui.EndCombo();
            }

            ImGui.SameLine();
            if (ImGui.SmallButton("^") && i > 0) (rules[i - 1], rules[i]) = (rules[i], rules[i - 1]);
            ImGui.SameLine();
            if (ImGui.SmallButton("v") && i < rules.Count - 1) (rules[i + 1], rules[i]) = (rules[i], rules[i + 1]);
            ImGui.SameLine();
            var delete = ImGui.SmallButton("X");

            var query = r.Query ?? "";
            if (ImGui.InputTextMultiline("##query", ref query, 4000, new Vector2(-1, ImGui.GetTextLineHeight() * 3))) r.Query = query;
            if (!string.IsNullOrWhiteSpace(r.Query) && LoadQuery(r.Query.Trim()).Exception is { } ex)
                ImGui.TextColored(new Vector4(1, 0.3f, 0.3f, 1), ex.Message);
            if (!string.IsNullOrWhiteSpace(r.TargetTab) && tabNames.Count > 0 && !tabNames.Contains(r.TargetTab))
                ImGui.TextColored(new Vector4(1, 0.7f, 0.2f, 1), $"No stash tab named \"{r.TargetTab}\"");
            ImGui.Separator();
            ImGui.PopID();

            if (delete)
            {
                rules.RemoveAt(i);
                i--;
            }
        }

        if (ImGui.Button("Add rule")) rules.Add(new StashRule());
        ImGui.SameLine();
        if (ImGui.Button("Add default templates")) rules.AddRange(DefaultStashRules());
    }

    private List<string> GetServerTabNames()
    {
        try
        {
            return InGameState.ServerData.PlayerStashTabs
                .Where(t => t.TabType != InventoryTabType.Folder)
                .OrderBy(t => t.VisibleIndex)
                .Select(t => t.Name)
                .ToList();
        }
        catch
        {
            return [];
        }
    }

    #endregion

    #region sorting

    private async SyncTask<bool> MoveItemsByRules()
    {
        // match first: nothing is clicked if no rule applies
        var compiled = Settings.StashRules
            .Where(r => r.Enabled && !string.IsNullOrWhiteSpace(r.Query) && !string.IsNullOrWhiteSpace(r.TargetTab))
            .Select(r => (Rule: r, Query: LoadQuery(r.Query.Trim()).Query))
            .Where(x => x.Query != null)
            .ToList();
        var dumpTabs = DumpTabNames();
        if (compiled.Count == 0 && dumpTabs.Count == 0)
        {
            DebugWindow.LogMsg("HighlightedItems: no usable stash rules or dump tabs");
            return false;
        }

        var groups = new Dictionary<string, List<ServerInventory.InventSlotItem>>();
        foreach (var slot in InventoryItemsToSort())
        {
            var data = new ItemData(slot.Item, GameController);
            foreach (var (rule, query) in compiled)
            {
                bool match;
                try { match = query.CompiledQuery(data); }
                catch { match = false; }
                if (!match) continue;
                if (!groups.TryGetValue(rule.TargetTab, out var list)) groups[rule.TargetTab] = list = [];
                list.Add(slot);
                break;
            }
        }

        if (groups.Count == 0 && (dumpTabs.Count == 0 || !InventoryItemsToSort().Any()))
        {
            DebugWindow.LogMsg("HighlightedItems: no inventory item matches a stash rule");
            return false;
        }

        if (!await MoveItemsCommonPreamble())
            return false;

        _prevMousePos = Mouse.GetCursorPosition();
        try
        {
            foreach (var (tabName, slots) in groups.OrderBy(g => TabOrderKey(g.Key)))
            {
                if (!InGameState.IngameUi.StashElement.IsVisible || !InGameState.IngameUi.InventoryPanel.IsVisible)
                    break;

                if (!await MoveSlotsToTab(tabName, slots))
                    return false;
            }

            // leftovers (no rule, or rule tab full/unreachable) go to dump tabs in order
            if (!await MoveLeftoversToDump(_ => true))
                return false;
        }
        finally
        {
            await StopMovingItems();
        }

        return true;
    }

    /// <summary>Moves whatever is still in the inventory and passes the filter to the dump tabs, in order.</summary>
    /// <returns>false only when the user cancelled</returns>
    private async SyncTask<bool> MoveLeftoversToDump(Predicate<Entity> filter)
    {
        foreach (var dumpTab in DumpTabNames())
        {
            if (!InGameState.IngameUi.StashElement.IsVisible || !InGameState.IngameUi.InventoryPanel.IsVisible)
                break;
            await Wait(TimeSpan.FromMilliseconds(250), false); // let server inventory catch up with the last clicks
            var left = InventoryItemsToSort().Where(x => filter(x.Item)).ToList();
            if (left.Count == 0)
                break;
            if (!await MoveSlotsToTab(dumpTab, left))
                return false;
        }

        return true;
    }

    private List<string> DumpTabNames() =>
        (Settings.DumpTabs ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();

    private IEnumerable<ServerInventory.InventSlotItem> InventoryItemsToSort() =>
        InGameState.ServerData.PlayerInventories[0].Inventory.InventorySlotItems.Where(x => !IsInIgnoreCell(x));

    /// <returns>false only when the user cancelled</returns>
    private async SyncTask<bool> MoveSlotsToTab(string tabName, List<ServerInventory.InventSlotItem> slots)
    {
        if (!await NavigateToTab(tabName))
        {
            DebugWindow.LogError($"HighlightedItems: could not open stash tab \"{tabName}\", skipping {slots.Count} item(s)");
            return !MoveCancellationRequested;
        }

        Keyboard.KeyDown(Keys.LControlKey);
        await Wait(KeyDelay, true);
        foreach (var slot in slots.OrderBy(x => x.PosX).ThenBy(x => x.PosY))
        {
            if (MoveCancellationRequested)
                return false;
            if (!InGameState.IngameUi.StashElement.IsVisible || !InGameState.IngameUi.InventoryPanel.IsVisible)
                break;
            _itemsToMove = [slot.GetClientRect()];
            await MoveItem(slot.GetClientRect().Center);
        }

        Keyboard.KeyUp(Keys.LControlKey);
        await Wait(KeyDelay, false);
        return true;
    }

    // Live UI is the only reliable source: after the user reorders tabs, ServerData.VisibleIndex and the
    // element child order no longer match the on-screen order, so tabs are found by label text every time.
    private Element TabBar => InGameState.IngameUi.StashElement.GetChildFromIndices(TabBarPath);
    private Element TopBar => TabBar?.GetChildAtIndex(0);

    // Right-side tab list (TabBar[4][2]): one row per top-level tab in on-screen order.
    private Element TabList => TabBar?.GetChildFromIndices(4, 2);

    private static Element TabLabel(Element tabButton) => tabButton?.GetChildFromIndices(0, 1);

    private static Element FindLabelIn(Element container, string name) =>
        container?.Children.Select(TabLabel).FirstOrDefault(l => l != null && l.Text == name);

    private int CurrentTopIndex =>
        InGameState.IngameUi.StashElement.StashInventoryPanel?.Children.ToList().FindIndex(x => x.IsVisible) ?? -1;

    private string VisibleTopIndexes() =>
        string.Join(",", InGameState.IngameUi.StashElement.StashInventoryPanel?.Children.Select((x, i) => x.IsVisible ? i : -1).Where(i => i >= 0) ?? []);

    private (int Index, Element Row) FindListRow(string name)
    {
        var rows = TabList?.Children;
        if (rows != null)
            for (var i = 0; i < rows.Count; i++)
                if (rows[i].IsVisible && TabLabel(rows[i])?.Text == name)
                    return (i, rows[i]);
        return (-1, null);
    }

    private Element FindFolderInnerLabel(string name) =>
        TabBar?.GetChildAtIndex(1)?.Children.Select(f => FindLabelIn(f.GetChildFromIndices(0, 1, 0), name)).FirstOrDefault(l => l != null);

    private List<string> FolderNames() =>
        InGameState.ServerData.PlayerStashTabs.Where(t => t.TabType == InventoryTabType.Folder).Select(t => t.Name).ToList();

    private long OpenInventoryAddress => FindVisibleStashFallback(InGameState.IngameUi.StashElement)?.Address ?? 0;

    /// <summary>On-screen order (list row); folder tabs sort at their folder.</summary>
    private float TabOrderKey(string name)
    {
        var (i, _) = FindListRow(name);
        if (i >= 0) return i;
        if (FindFolderInnerLabel(name) != null && FolderNames().Select(f => FindListRow(f).Index).FirstOrDefault(x => x >= 0, -1) is var fi and >= 0)
            return fi + 0.5f;
        return float.MaxValue;
    }

    private async SyncTask<bool> NavigateToTab(string name)
    {
        if (TabList is not { IsVisible: true })
        {
            DebugWindow.LogError("HighlightedItems: open the stash tab list (right side of the stash) so tabs can be clicked");
            return false;
        }

        bool ok;
        var (index, row) = FindListRow(name);
        if (index >= 0)
            ok = await OpenListRow(index, row);
        else
        {
            ok = false;
            if (FindFolderInnerLabel(name) == null) return false;
            // shortcut: tries every folder until the inner tab shows up; fine for a few folders
            foreach (var folder in FolderNames())
            {
                if (MoveCancellationRequested) return false;
                var (fi, frow) = FindListRow(folder);
                if (fi < 0 || !await OpenListRow(fi, frow)) continue;
                await Wait(TimeSpan.FromMilliseconds(150), false);
                if (FindFolderInnerLabel(name) is { } inner && InTopBarView(inner))
                {
                    ok = await OpenInnerLabel(() => FindFolderInnerLabel(name));
                    break;
                }
            }
        }

        if (ok) await WaitUntil(() => OpenInventoryAddress != 0, TimeSpan.FromMilliseconds(1500)); // unloaded tab: wait for its content
        return ok;
    }

    // List row order != panel order after the user reorders tabs (measured: "belts" row 16 opens panel 28),
    // so a switch is detected by the set of visible panels changing, not by index.
    private async SyncTask<bool> OpenListRow(int index, Element row)
    {
        // StashElement.Inventories = live on-screen tab order; IndexVisibleStash = open tab in that list (verified live)
        var stash = InGameState.IngameUi.StashElement;
        var name = TabLabel(row)?.Text;
        var target = stash.Inventories?.FindIndex(x => x.TabName == name) ?? -1;
        if (target >= 0)
        {
            if (stash.IndexVisibleStash != target)
            {
                var pos = row.GetClientRect().Center;
                await ClickAt(pos);
                var opened = await WaitUntil(() => stash.IndexVisibleStash == target, TimeSpan.FromMilliseconds(2500));
                LogNavClick($"{name} (open index -> {stash.IndexVisibleStash}, want {target})", pos, opened);
                if (!opened) return false;
            }
            // first open of a tab loads its items from the server
            await WaitUntil(() => stash.Inventories?.ElementAtOrDefault(target)?.Inventory is { Address: not 0 } inv && stash.VisibleStash?.Address == inv.Address,
                TimeSpan.FromMilliseconds(1500));
            return true;
        }

        if (await ClickRowAndWaitChange(row)) return true;

        // no change: the tab was already open, or the click was lost. Visit the nearest visible row and come back.
        var rows = TabList?.Children;
        var other = rows?.Select((r, i) => (r, i)).Where(x => x.i != index && x.r.IsVisible)
            .OrderBy(x => Math.Abs(x.i - index)).Select(x => x.r).FirstOrDefault();
        if (other == null) return true; // only tab, so it is the open one
        if (!await ClickRowAndWaitChange(other)) return false;
        var again = FindListRow(TabLabel(row)?.Text).Row;
        return again != null && await ClickRowAndWaitChange(again);
    }

    private async SyncTask<bool> ClickRowAndWaitChange(Element row)
    {
        var before = VisibleTopIndexes();
        var pos = row.GetClientRect().Center;
        await ClickAt(pos);
        var beforeInv = OpenInventoryAddress;
        var changed = await WaitUntil(() => VisibleTopIndexes() != before || OpenInventoryAddress != beforeInv, TimeSpan.FromMilliseconds(2500)); // first open of a tab waits for the server
        LogNavClick($"{TabLabel(row)?.Text} (visible panels {before} -> {VisibleTopIndexes()})", pos, changed);
        return changed;
    }

    /// <summary>Folder inner tab (top sub-bar). Verified by the open inventory changing.</summary>
    private async SyncTask<bool> OpenInnerLabel(Func<Element> find)
    {
        // shortcut: inner tabs scrolled out of the sub-bar are not reachable; add scrolling if a folder holds many tabs
        var label = find();
        if (label == null || !InTopBarView(label)) return false;
        if (await ClickAndWaitChange(label)) return true;

        // nothing changed: tab was already open, or the click was lost. Visit the nearest neighbour and come back.
        var lx = label.GetClientRect().Center.X;
        var other = label.Parent?.Parent?.Parent?.Children.Select(TabLabel)
            .Where(x => x != null && x.Address != label.Address && !string.IsNullOrEmpty(x.Text) && InTopBarView(x))
            .OrderBy(x => Math.Abs(x.GetClientRect().Center.X - lx))
            .FirstOrDefault();
        if (other == null) return true; // only tab in this folder, so it is the open one
        if (!await ClickAndWaitChange(other)) return false;
        label = find();
        return label != null && InTopBarView(label) && await ClickAndWaitChange(label);
    }

    private async SyncTask<bool> ClickAndWaitChange(Element label)
    {
        var before = OpenInventoryAddress;
        var pos = label.GetClientRect().Center;
        await ClickAt(pos);
        var changed = await WaitUntil(() => OpenInventoryAddress != before, TabSwitchTimeout);
        LogNavClick(label.Text, pos, changed);
        return changed;
    }

    /// <summary>Top bar labels are clickable only inside the bar's own view (the scroll arrows cover the rest).</summary>
    private bool InTopBarView(Element e)
    {
        var r = e.GetClientRect();
        var view = TopBar?.GetClientRect() ?? default;
        return e.IsVisible && r.Width > 0 && r.Left >= view.Left && r.Right <= view.Right;
    }

    private readonly List<(string Name, Vector2 Pos, bool Changed, DateTime Time)> _debugClicks = [];

    private void LogNavClick(string name, Vector2 pos, bool changed)
    {
        if (!Settings.DebugTabNavigation)
        {
            if (!changed) DebugWindow.LogMsg($"HI nav: click \"{name}\" at {pos.X:0},{pos.Y:0} -> NO change"); // failures always logged
            return;
        }
        _debugClicks.Add((name, pos, changed, DateTime.Now));
        if (_debugClicks.Count > 12) _debugClicks.RemoveAt(0);
        DebugWindow.LogMsg($"HI nav: click \"{name}\" at {pos.X:0},{pos.Y:0} (+window {WindowOffset.X:0},{WindowOffset.Y:0}) -> {(changed ? "tab changed" : "NO change")}");
    }

    /// <summary>Debug overlay: tab list rows and folder tabs the plugin can click (green) or not (red), plus recent clicks.</summary>
    private void DrawTabDebug()
    {
        if (!Settings.DebugTabNavigation || InGameState?.IngameUi?.StashElement is not { IsVisible: true })
            return;
        using var _textSize = TextSizing.TextSize.Use(Graphics, Settings.TextSizes.DebugText);
        var rows = TabList?.Children ?? [];
        for (var i = 0; i < rows.Count; i++)
        {
            if (!rows[i].IsVisible) continue;
            var r = rows[i].GetClientRect();
            var color = TabList.IsVisible ? Color.LimeGreen : Color.Red;
            Graphics.DrawFrame(r.TopLeft, r.BottomRight, color, 1);
            Graphics.DrawText($"{i}", new Vector2(r.Right + 4, r.Y + 4), color);
        }

        foreach (var l in TabBar?.GetChildAtIndex(1)?.Children.SelectMany(f => f.GetChildFromIndices(0, 1, 0)?.Children.Select(TabLabel) ?? []) ?? [])
        {
            if (l == null || !l.IsVisible || string.IsNullOrEmpty(l.Text)) continue;
            var r = l.GetClientRect();
            var color = InTopBarView(l) ? Color.LimeGreen : Color.Red;
            Graphics.DrawFrame(r.TopLeft, r.BottomRight, color, 1);
        }

        if (TopBar is { } top)
        {
            var v = top.GetClientRect();
            Graphics.DrawFrame(v.TopLeft, v.BottomRight, Color.Cyan, 1);
        }

        Graphics.DrawText($"open tab index: {CurrentTopIndex}", new Vector2(TabList?.GetClientRect().X ?? 0, (TabList?.GetClientRect().Bottom ?? 0) + 6), Color.White);
        for (var i = 0; i < _debugClicks.Count; i++)
        {
            var (name, pos, changed, time) = _debugClicks[i];
            if (DateTime.Now - time > TimeSpan.FromSeconds(15)) continue;
            var c = changed ? Color.Yellow : Color.OrangeRed;
            Graphics.DrawFrame(pos - new Vector2(6, 6), pos + new Vector2(6, 6), c, 2);
            Graphics.DrawText($"{i + 1}:{name}", pos + new Vector2(8, 8), c);
        }
    }

    private async SyncTask<bool> ClickAt(Vector2 pos)
    {
        Mouse.moveMouse(pos + WindowOffset);
        await Wait(MouseMoveDelay, false);
        Mouse.LeftDown();
        await Wait(MouseDownDelay, false);
        Mouse.LeftUp();
        await Wait(MouseUpDelay, false);
        return true;
    }

    private async SyncTask<bool> WaitUntil(Func<bool> condition, TimeSpan timeout)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (sw.Elapsed < timeout)
        {
            if (condition()) return true;
            await TaskUtils.NextFrame();
        }

        return condition();
    }

    #endregion
}
