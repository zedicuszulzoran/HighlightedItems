using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using ExileCore2.Shared.Attributes;
using ExileCore2.Shared.Interfaces;
using ExileCore2.Shared.Nodes;
using Vector2 = System.Numerics.Vector2;

namespace HighlightedItems;

public class Settings : ISettings
{
    [IgnoreMenu]
    public bool[,] IgnoredCells { get; set; } = new bool[5, 12];

    public ToggleNode Enable { get; set; } = new(true);
    public TextSizing.TextSizeSettings TextSizes { get; set; } = new();

    [Menu("Enable Inventory Dump Button")]
    public ToggleNode DumpButtonEnable { get; set; } = new(true);

    public ToggleNode ShowStackSizes { get; set; } = new(true);

    [Menu("Show Stack Count Next to Stack Size")]
    public ToggleNode ShowStackCountWithSize { get; set; } = new(true);

    public HotkeyNode MoveToInventoryHotkey { get; set; } = new(Keys.F1);
    public ToggleNode UseMoveToInventoryAsMoveToStashWhenNoHighlights { get; set; } = new(false);
    public HotkeyNode MoveToStashHotkey { get; set; } = new(Keys.None);
    public ToggleNode InvertSelection { get; set; } = new(false);
    [Menu("Show Stash Custom Filter Window")]
    public ToggleNode ShowStashCustomFilterWindow { get; set; } = new(true);

    [Menu("Show Inventory Custom Filter Window")]
    public ToggleNode ShowInventoryCustomFilterWindow { get; set; } = new(true);
    public ToggleNode ResetCustomFilterOnPanelClose { get; set; } = new(true);
    public ToggleNode UsePopupForFilterSelector { get; set; } = new(false);
    public RangeNode<int> CustomFilterFrameThickness { get; set; } = new(2, 1, 20);
    public ColorNode CustomFilterFrameColor { get; set; } = new(Color.Violet);
    public RangeNode<float> CustomFilterBorderRounding { get; set; } = new(0, 0, 25);
    public RangeNode<int> CustomFilterBorderDeflation { get; set; } = new(8, 0, 100);

    public RangeNode<int> ExtraDelay { get; set; } = new(20, 0, 100);

    [Menu("Use Thread.Sleep", "Is a little faster, but HUD will hang while clicking")]
    public ToggleNode UseThreadSleep { get; set; } = new(false);

    [Menu("Idle mouse delay", "Wait this long after the user lets go of the button and stops moving the mouse")]
    public RangeNode<int> IdleMouseDelay { get; set; } = new(200, 0, 1000);

    public ToggleNode CancelWithRightMouseButton { get; set; } = new(true);

    public ToggleNode VerifyTargetInventoryIsOpened { get; set; } = new(true);

    public ToggleNode VerifyButtonIsNotObstructed { get; set; } = new(true);

    [Menu("Move to Inventory Button Size", "Size in pixels of the round arrow buttons on your stash")]
    public RangeNode<int> MoveToInventoryButtonSize { get; set; } = new(37, 16, 150);

    [Menu("Move to Stash Button Size", "Size in pixels of the round arrow button on your inventory")]
    public RangeNode<int> MoveToStashButtonSize { get; set; } = new(74, 16, 150);

    [Menu("Sort To Stash Button Size", "Size in pixels of the gold arrow button on your inventory")]
    public RangeNode<int> SortToStashButtonSize { get; set; } = new(74, 16, 150);

    [Menu("Show Button Tooltips", "Says what each button does when you hover over it")]
    public ToggleNode ShowButtonTips { get; set; } = new(true);

    [Menu("Take From Stash Button Colour", "The button under your stash")]
    public ColorNode TakeButtonColor { get; set; } = new(Color.FromArgb(255, 90, 160, 255));

    [Menu("Take From Stash Top Button Colour", "The button above your stash")]
    public ColorNode TakeTopButtonColor { get; set; } = new(Color.FromArgb(255, 225, 110, 255));

    [Menu("Move to Stash Button Colour", "The first button above your inventory")]
    public ColorNode MoveToStashButtonColor { get; set; } = new(Color.FromArgb(255, 255, 105, 60));

    [Menu("Sort To Stash Button Colour", "The second button above your inventory")]
    public ColorNode SortToStashButtonColor { get; set; } = new(Color.FromArgb(255, 255, 215, 40));

    // False until the saved size from before the default was doubled has been updated once
    [IgnoreMenu]
    public bool StashButtonSizeDoubled { get; set; }

    public ToggleNode UseCustomMoveToStashButtonPosition { get; set; } = new(false);

    [ConditionalDisplay(nameof(UseCustomMoveToStashButtonPosition))]
    public RangeNode<Vector2> CustomMoveToStashButtonPosition { get; set; } = new(Vector2.Zero, Vector2.Zero, Vector2.One * 6000);

    public ToggleNode UseCustomMoveToInventoryButtonPosition { get; set; } = new(false);

    [ConditionalDisplay(nameof(UseCustomMoveToInventoryButtonPosition))]
    public RangeNode<Vector2> CustomMoveToInventoryButtonPosition { get; set; } = new(Vector2.Zero, Vector2.Zero, Vector2.One * 6000);

    [IgnoreMenu]
    public List<string> SavedFilters { get; set; } = [];

    [IgnoreMenu]
    public List<SavedFilter> SavedFilterEntries { get; set; } = [];

    [IgnoreMenu]
    public bool OpenSavedFilterList { get; set; } = true;

    [Menu("Enable Sort To Stash Button", "Inventory button that moves items to stash tabs by the rules below")]
    public ToggleNode SortButtonEnable { get; set; } = new(true);

    public HotkeyNode SortToStashHotkey { get; set; } = new(Keys.None);

    [Menu("Debug Tab Navigation", "Draw found stash tab labels and plugin clicks; log each click")]
    public ToggleNode DebugTabNavigation { get; set; } = new(false);

    [IgnoreMenu]
    public List<StashRule> StashRules { get; set; } = null;

    [IgnoreMenu]
    public int StashRulesVersion { get; set; } = 0;

    // Comma-separated stash tabs for items that were left in the inventory. Empty turns it off
    [IgnoreMenu]
    public string DumpTabs { get; set; } = "DUMP";

}