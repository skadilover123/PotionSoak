using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Screens.CardSelection;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;

namespace PotionSoak;

// Lives inside the native card-selection screen, never in a separate Window.
internal static class PotionPicker
{
    private const float HudGap = 10f;
    private const float BarHeight = 112f;
    private const float BarWidth = 980f;
    private const float BarToCards = 16f;
    private const float BottomInset = 72f;
    private const float FallbackHudBottom = 150f; // Native top bar plus one relic row.

    private static readonly System.Reflection.FieldInfo EnchantmentField =
        AccessTools.Field(typeof(NDeckEnchantSelectScreen), "_enchantment");
    private static readonly System.Reflection.FieldInfo SelectionField =
        AccessTools.Field(typeof(NDeckEnchantSelectScreen), "_selectedCards");

    internal static async Task<(CardModel? Card, int PotionIndex)> Show(
        IReadOnlyList<CardModel> cards, IReadOnlyList<PotionModel> potions,
        int completed, int capacity, int spent)
    {
        int remaining = Math.Max(0, capacity - spent);
        int potionIndex = 0;
        for (int i = 0; i < potions.Count; i++)
        {
            if (CauldronRules.Potency(potions[i]) > remaining) continue;
            potionIndex = i;
            break;
        }
        var prefs = new CardSelectorPrefs(new LocString("rest_site_ui", "POTION_SOAK_PICK_CARD"), 1)
        {
            Cancelable = true, RequireManualConfirmation = true
        };
        var screen = NDeckEnchantSelectScreen.ShowScreen(cards,
            SoakCatalog.Find(potions[potionIndex])!.Enchantment, 1, prefs);
        var grid = screen.GetNode<NCardGrid>("%CardGrid");
        var previewContainer = screen.GetNode<Control>("%EnchantSinglePreviewContainer");
        var preview = previewContainer.GetNode<NEnchantPreview>("EnchantPreview");
        screen.GetNode<Control>("%EnchantmentDescriptionContainer").Hide();
        float barTop = TopHudBottom(screen) + HudGap;
        var bar = BuildBar(completed, capacity, spent, potions, barTop, out var barUi);
        screen.AddChild(bar);
        // A separate clipped parent reserves the header even when the native grid
        // recenters its scroll contents or resets its own top-bar inset.
        var cardViewport = new Control
        {
            Name = "PotionSoakCardViewport", AnchorRight = 1, AnchorBottom = 1,
            OffsetTop = bar.OffsetBottom + BarToCards, OffsetBottom = -BottomInset, ClipContents = true,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        screen.AddChild(cardViewport);
        screen.MoveChild(cardViewport, grid.GetIndex());
        grid.Reparent(cardViewport, false);
        grid.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        // Native holders already include 80px of top padding. Cancel that inset
        // so two rows fit beneath the HUD-aware toolbar in the reference viewport.
        grid.YOffset = -80;
        screen.GetNode<Control>("%BottomLabel").Set("text",
            "[center]选择药水 · 悬停卡牌查看档位效果 · 点击卡牌预览浸泡[/center]");
        CardModel? hovered = null;

        void Refresh()
        {
            var definition = SoakCatalog.Find(potions[potionIndex])!;
            int potency = CauldronRules.Potency(potions[potionIndex]);
            EnchantmentField.SetValue(screen, definition.Enchantment);
            for (int i = 0; i < barUi.Buttons.Count; i++)
                barUi.Buttons[i].SetPressedNoSignal(i == potionIndex);
            barUi.UpdateVisuals(potionIndex);
            if (previewContainer.Visible &&
                ((HashSet<CardModel>)SelectionField.GetValue(screen)!).FirstOrDefault() is { } card)
            {
                hovered = card;
                preview.Init(card, definition.Enchantment, 1);
            }
            barUi.PotionName.Text = $"{definition.Name} · 药力 {potency}";
            barUi.Effect.Text = TriggerText(definition) + "：" +
                definition.EffectFor(hovered?.IsUpgraded ?? false);
            barUi.Effect.TooltipText = Details(definition, potency);
        }
        for (int i = 0; i < barUi.Buttons.Count; i++)
        {
            int index = i;
            barUi.Buttons[i].Pressed += () => { potionIndex = index; Refresh(); };
        }
        // Native grid recycles holders. Read the current CardModel in each callback.
        var hooked = new Dictionary<ulong, (Control Holder, Control Hitbox, Action Hover)>();
        void TrackVisibleCards()
        {
            if (!GodotObject.IsInstanceValid(screen) || !screen.IsInsideTree()) return;
            foreach (var holder in grid.CurrentlyDisplayedCardHolders)
            {
                if (hooked.ContainsKey(holder.GetInstanceId())) continue;
                void Hover()
                {
                    if (previewContainer.Visible) return;
                    hovered = holder.CardModel;
                    Refresh();
                }
                var hitbox = holder.GetNode<Control>("%Hitbox");
                holder.FocusEntered += Hover;
                hitbox.MouseEntered += Hover;
                hooked.Add(holder.GetInstanceId(), (holder, hitbox, Hover));
            }
        }
        var tree = screen.GetTree();
        tree.ProcessFrame += TrackVisibleCards;
        Refresh();
        try
        {
            var selected = (await screen.CardsSelected()).SingleOrDefault();
            // Native completion runs before Remove. Yield so Remove finishes first.
            if (GodotObject.IsInstanceValid(bar)) bar.Hide();
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            return (selected, selected is null ? -1 : potionIndex);
        }
        catch (OperationCanceledException)
        {
            // Scene teardown cancels CardsSelected(); cancel the soak without
            // letting that asynchronous cancellation escape the rest-site choice.
            return (null, -1);
        }
        finally
        {
            tree.ProcessFrame -= TrackVisibleCards;
            foreach (var hook in hooked.Values)
            {
                if (GodotObject.IsInstanceValid(hook.Holder)) hook.Holder.FocusEntered -= hook.Hover;
                if (GodotObject.IsInstanceValid(hook.Hitbox)) hook.Hitbox.MouseEntered -= hook.Hover;
            }
            if (GodotObject.IsInstanceValid(screen) && screen.IsInsideTree() &&
                !screen.IsQueuedForDeletion()) NOverlayStack.Instance?.Remove(screen);
        }
    }

    private static string TriggerText(SoakDefinition definition) =>
        ((SoakedEnchantment)definition.Enchantment).TriggerText;

    // The native relic inventory and top-bar backdrop draw above this overlay.
    // Measure them in viewport coordinates so the picker starts beneath the
    // actual HUD instead of at a fixed offset that covers the relic row.
    private static float TopHudBottom(Control screen)
    {
        var globalUi = NRun.Instance?.GlobalUi;
        if (globalUi is null || !globalUi.IsVisibleInTree()) return FallbackHudBottom;
        float bottom = 0f;
        var topBar = globalUi.TopBar;
        if (topBar is not null && topBar.IsVisibleInTree())
        {
            foreach (var child in topBar.GetChildren())
            {
                if (child is not Control control || !control.IsVisibleInTree()) continue;
                var rect = control.GetGlobalRect();
                // Ignore full-screen helpers/decorations; the visible HUD
                // controls and their backdrop are all within this height.
                if (rect.Size.Y > 0f && rect.Size.Y <= 140f)
                    bottom = Math.Max(bottom, rect.Position.Y + rect.Size.Y);
            }
        }
        var relics = globalUi.RelicInventory;
        if (relics is not null && relics.IsVisibleInTree())
        {
            foreach (var child in relics.GetChildren())
            {
                if (child is not Control control || !control.IsVisibleInTree()) continue;
                var rect = control.GetGlobalRect();
                bottom = Math.Max(bottom, rect.Position.Y + rect.Size.Y);
            }
        }
        if (bottom <= 0f) return FallbackHudBottom;
        return (screen.GetGlobalTransform().AffineInverse() * new Vector2(0f, bottom)).Y;
    }

    private static string Details(SoakDefinition definition, int potency)
    {
        var trigger = TriggerText(definition);
        return definition.Name + $"\n药力：{potency}\n未升级（{trigger}）：" +
            definition.Effect + $"\n已升级（{trigger}）：" + definition.EffectFor(true);
    }

    private sealed class BarUi
    {
        public Label PotionName = null!;
        public Label Effect = null!;
        public List<Button> Buttons = null!;
        public Action<int> UpdateVisuals = null!;
    }

    private static Control BuildBar(int completed, int capacity, int spent,
        IReadOnlyList<PotionModel> potions, float top, out BarUi ui)
    {
        var boldFont = ResourceLoader.Load<Font>(
            "res://themes/fonts/zhs/source_han_serif_sc_bold_shared.tres");
        var bodyFont = ResourceLoader.Load<Font>(
            "res://themes/fonts/zhs/source_han_serif_sc_medium_shared.tres");
        var slabTexture = ResourceLoader.Load<Texture2D>(
            "res://images/atlases/ui_atlas.sprites/settings_tab_selected.tres");
        var slotTexture = ResourceLoader.Load<Texture2D>(
            "res://images/atlases/ui_atlas.sprites/event_button.tres");
        var ringTexture = ResourceLoader.Load<Texture2D>(
            "res://images/atlases/ui_atlas.sprites/event_button_outline.tres");

        float half = BarWidth * 0.5f;
        var bar = new Control
        {
            Name = "PotionSoakBar", AnchorLeft = .5f, AnchorRight = .5f,
            OffsetLeft = -half, OffsetRight = half, OffsetTop = top, OffsetBottom = top + BarHeight,
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        bar.AddChild(new NinePatchRect
        {
            Name = "StoneBackdrop", Texture = slabTexture,
            PatchMarginLeft = 48, PatchMarginTop = 42, PatchMarginRight = 48, PatchMarginBottom = 42,
            AnchorRight = 1, AnchorBottom = 1, MouseFilter = Control.MouseFilterEnum.Ignore
        });
        var margin = new MarginContainer
        {
            AnchorRight = 1, AnchorBottom = 1, MouseFilter = Control.MouseFilterEnum.Ignore
        };
        margin.AddThemeConstantOverride("margin_left", 24);
        margin.AddThemeConstantOverride("margin_right", 24);
        margin.AddThemeConstantOverride("margin_top", 16);
        margin.AddThemeConstantOverride("margin_bottom", 16);
        bar.AddChild(margin);
        var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 22);
        margin.AddChild(row);

        var scroll = new ScrollContainer
        {
            CustomMinimumSize = new Vector2(Math.Min(potions.Count, 5) * 70 - 8, 66),
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Auto,
            VerticalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        row.AddChild(scroll);
        var icons = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        icons.AddThemeConstantOverride("separation", 8);
        scroll.AddChild(icons);
        var buttons = new List<Button>();
        var rings = new List<NinePatchRect>();
        var outlines = new List<TextureRect>();
        foreach (var potion in potions)
        {
            int potency = CauldronRules.Potency(potion);
            bool affordable = potency <= capacity - spent;
            var button = new Button
            {
                Name = "Potion" + buttons.Count,
                ToggleMode = true, CustomMinimumSize = new Vector2(62, 62),
                TooltipText = Details(SoakCatalog.Find(potion)!, potency) +
                    (affordable ? "" : "\n本次剩余药力不足"),
                Disabled = !affordable,
                FocusMode = affordable ? Control.FocusModeEnum.All : Control.FocusModeEnum.None,
            };
            button.AddThemeStyleboxOverride("normal", StoneSlot(slotTexture, new Color(0.8f, 0.85f, 0.9f)));
            button.AddThemeStyleboxOverride("hover", StoneSlot(slotTexture, Colors.White));
            button.AddThemeStyleboxOverride("pressed", StoneSlot(slotTexture, new Color(1f, 0.92f, 0.78f)));
            button.AddThemeStyleboxOverride("hover_pressed", StoneSlot(slotTexture, new Color(1f, 0.96f, 0.85f)));
            button.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
            button.AddThemeStyleboxOverride("disabled", StoneSlot(slotTexture, new Color(0.4f, 0.44f, 0.5f, 0.55f)));

            // Same Image + behind-parent Outline layering as native NPotion.
            var image = new TextureRect
            {
                Name = "Bottle", Texture = potion.Image,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                AnchorRight = 1, AnchorBottom = 1,
                OffsetLeft = 11, OffsetTop = 9, OffsetRight = -11, OffsetBottom = -11,
                Modulate = affordable ? Colors.White : new Color(1, 1, 1, 0.4f),
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            var outline = new TextureRect
            {
                Name = "Outline", Texture = potion.Outline,
                ShowBehindParent = true,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                AnchorRight = 1, AnchorBottom = 1,
                Modulate = new Color(0, 0, 0, 0.5f),
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            image.AddChild(outline);
            button.AddChild(image);

            var ring = new NinePatchRect
            {
                Name = "SelectionRing", Texture = ringTexture,
                PatchMarginLeft = 30, PatchMarginTop = 24, PatchMarginRight = 30, PatchMarginBottom = 24,
                AnchorRight = 1, AnchorBottom = 1,
                OffsetLeft = -5, OffsetTop = -5, OffsetRight = 5, OffsetBottom = 5,
                MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false
            };
            button.AddChild(ring);

            var cost = Text(potency.ToString(), bodyFont, 15, "#FFF6E2");
            cost.AnchorLeft = 1; cost.AnchorRight = 1; cost.AnchorTop = 1; cost.AnchorBottom = 1;
            cost.OffsetLeft = -24; cost.OffsetRight = -4; cost.OffsetTop = -20; cost.OffsetBottom = -2;
            cost.HorizontalAlignment = HorizontalAlignment.Right;
            cost.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.85f));
            cost.AddThemeConstantOverride("outline_size", 6);
            button.AddChild(cost);

            icons.AddChild(button);
            buttons.Add(button);
            rings.Add(ring);
            outlines.Add(outline);
        }

        var info = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        info.AddThemeConstantOverride("separation", 4);
        row.AddChild(info);
        var header = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        header.AddThemeConstantOverride("separation", 12);
        info.AddChild(header);
        header.AddChild(Text("药水浸泡", boldFont, 22, "#EFC851"));
        var potionName = Text("", boldFont, 17, "#D8C2F0");
        potionName.VerticalAlignment = VerticalAlignment.Center;
        header.AddChild(potionName);
        var budget = Text($"药力已用 {spent}/{capacity}  ·  已浸泡 {completed} 张", bodyFont, 15, "#D5CDBD");
        budget.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        budget.HorizontalAlignment = HorizontalAlignment.Right;
        budget.VerticalAlignment = VerticalAlignment.Center;
        header.AddChild(budget);

        var effect = Text("", bodyFont, 17, "#FFF6E2");
        effect.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        effect.MaxLinesVisible = 2;
        effect.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        effect.CustomMinimumSize = new Vector2(320, 26);
        info.AddChild(effect);

        int SelectedIndex() => buttons.FindIndex(b => b.ButtonPressed);
        void UpdateVisuals(int selected)
        {
            for (int i = 0; i < buttons.Count; i++)
            {
                bool active = i == selected;
                bool hover = buttons[i].IsHovered() || buttons[i].HasFocus();
                rings[i].Visible = active || hover;
                rings[i].Modulate = active
                    ? new Color(0.94f, 0.78f, 0.32f, 0.95f)
                    : new Color(0.85f, 0.78f, 0.96f, 0.7f);
                outlines[i].Modulate = active
                    ? new Color(0.94f, 0.78f, 0.32f, 0.95f)
                    : hover ? new Color(0.78f, 0.60f, 0.95f, 0.85f) : new Color(0, 0, 0, 0.5f);
            }
        }
        foreach (var button in buttons)
        {
            button.MouseEntered += () => UpdateVisuals(SelectedIndex());
            button.MouseExited += () => UpdateVisuals(SelectedIndex());
            button.FocusEntered += () => UpdateVisuals(SelectedIndex());
            button.FocusExited += () => UpdateVisuals(SelectedIndex());
        }

        ui = new BarUi
        {
            PotionName = potionName, Effect = effect,
            Buttons = buttons, UpdateVisuals = UpdateVisuals
        };
        return bar;
    }

    private static Label Text(string text, Font font, int size, string color, bool expand = false)
    {
        var label = new Label { Text = text, MouseFilter = Control.MouseFilterEnum.Ignore };
        label.AddThemeFontOverride("font", font);
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", new Color(color));
        label.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.5f));
        label.AddThemeConstantOverride("shadow_offset_x", 2);
        label.AddThemeConstantOverride("shadow_offset_y", 1);
        if (expand) label.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        return label;
    }

    private static StyleBoxTexture StoneSlot(Texture2D texture, Color tint) => new()
    {
        Texture = texture,
        TextureMarginLeft = 26, TextureMarginTop = 22,
        TextureMarginRight = 26, TextureMarginBottom = 22,
        ContentMarginLeft = 4, ContentMarginTop = 4,
        ContentMarginRight = 4, ContentMarginBottom = 4,
        ModulateColor = tint
    };
}
