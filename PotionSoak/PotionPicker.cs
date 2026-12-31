using Godot;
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
    private const float FallbackHudBottom = 150f; // Native top bar plus one relic row.

    private static readonly System.Reflection.FieldInfo EnchantmentField =
        Compatibility.FindField(typeof(NDeckEnchantSelectScreen), "_enchantment", typeof(EnchantmentModel))!;
    private static readonly System.Reflection.FieldInfo SelectionField =
        Compatibility.FindField(typeof(NDeckEnchantSelectScreen), "_selectedCards", typeof(HashSet<CardModel>))!;
    private static readonly System.Reflection.MethodInfo? CloseMethod =
        typeof(NDeckEnchantSelectScreen).GetMethod("CloseSelection",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

    internal static async Task<(CardModel? Card, int PotionIndex)> Show(
        IReadOnlyList<CardModel> cards, IReadOnlyList<PotionModel> potions,
        int completed, int capacity, int spent, int totalPotency)
    {
        Compatibility.Report(Compatibility.Inspect());
        var assets = LoadBarAssets();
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
        if (assets is null || EnchantmentField is null || SelectionField is null)
            return await PickNative(screen, potionIndex);
        var grid = screen.GetNodeOrNull<NCardGrid>("%CardGrid");
        var previewContainer = screen.GetNodeOrNull<Control>("%EnchantSinglePreviewContainer");
        var preview = previewContainer?.GetNodeOrNull<NEnchantPreview>("EnchantPreview");
        var descriptionContainer = screen.GetNodeOrNull<Control>("%EnchantmentDescriptionContainer");
        var bottomLabel = screen.GetNodeOrNull<Control>("%BottomLabel");
        if (grid is null || previewContainer is null || preview is null ||
            descriptionContainer is null || bottomLabel is null)
        {
            Compatibility.WarnOnce("picker-native-nodes",
                "原生选牌界面缺少 CardGrid、EnchantPreview、EnchantmentDescriptionContainer 或 BottomLabel",
                Compatibility.PickerFallback);
            return await PickNative(screen, potionIndex);
        }
        descriptionContainer.Hide();
        var metrics = SoakBarLayout.Compute(screen.Size.X, screen.Size.Y, potions.Count);
        float barTop = SoakBarLayout.BarTop(TopHudBottom(screen));
        var bar = BuildBar(completed, capacity, spent, potions, barTop, metrics, assets, out var barUi);
        screen.AddChild(bar);
        WireBarFocus(barUi);
        // A separate clipped parent reserves the header even when the native grid
        // recenters its scroll contents or resets its own top-bar inset.
        var cardViewport = new Control
        {
            Name = "PotionSoakCardViewport", AnchorRight = 1, AnchorBottom = 1,
            OffsetTop = SoakBarLayout.CardViewportTop(barTop, metrics),
            OffsetBottom = -metrics.BottomInset, ClipContents = true,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        screen.AddChild(cardViewport);
        screen.MoveChild(cardViewport, grid.GetIndex());
        grid.Reparent(cardViewport, false);
        grid.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        // Native holders already include 80px of top padding. Cancel that inset
        // so two rows fit beneath the HUD-aware toolbar in the reference viewport.
        grid.YOffset = -80;
        CardModel? hovered = null;
        int? inspectedPotion = null;

        void Refresh()
        {
            var activeDefinition = SoakCatalog.Find(potions[potionIndex])!;
            int activePotency = CauldronRules.Potency(potions[potionIndex]);
            EnchantmentField.SetValue(screen, activeDefinition.Enchantment);
            for (int i = 0; i < barUi.Buttons.Count; i++)
                barUi.Buttons[i].SetPressedNoSignal(i == potionIndex);
            barUi.UpdateVisuals(potionIndex, inspectedPotion);
            if (previewContainer.Visible &&
                ((HashSet<CardModel>)SelectionField.GetValue(screen)!).FirstOrDefault() is { } card)
            {
                hovered = card;
                preview.Init(card, activeDefinition.Enchantment, 1);
            }
            int displayIndex = inspectedPotion is { } di && di >= 0 && di < potions.Count ? di : potionIndex;
            var shownDef = SoakCatalog.Find(potions[displayIndex])!;
            int shownPotency = CauldronRules.Potency(potions[displayIndex]);
            barUi.PotionName.Text = $"{shownDef.Potion.Title.GetFormattedText()} · " +
                SoakUiText.Get(SoakUiText.PotencyKey, ("cost", shownPotency));
            string effectLine = TriggerText(shownDef) + "：" + shownDef.EffectFor(hovered?.IsUpgraded ?? false);
            if (shownPotency <= remaining)
            {
                barUi.Effect.Text = effectLine;
                barUi.Effect.AddThemeColorOverride("font_color", new Color("#FFF6E2"));
            }
            else
            {
                barUi.Effect.Text = SoakUiText.Get(SoakUiText.NoPotencyKey,
                    ("cost", shownPotency), ("remaining", remaining)) + "\n" + shownDef.EffectFor(hovered?.IsUpgraded ?? false);
                barUi.Effect.AddThemeColorOverride("font_color", new Color("#FF9B85"));
            }
            barUi.Effect.TooltipText = Details(shownDef, shownPotency);
            string warning = CauldronRules.NextTrialWarning(totalPotency, activePotency);
            string pickerHint = SoakUiText.Get(SoakUiText.PickerHintKey);
            bottomLabel.Set("text", warning.Length == 0
                ? $"[center]{pickerHint}[/center]"
                : $"[center][color=#FFD166]{warning}[/color]\n{pickerHint}[/center]");
        }
        for (int i = 0; i < barUi.Buttons.Count; i++)
        {
            int index = i;
            var button = barUi.Buttons[i];
            button.Pressed += () =>
            {
                if (barUi.Affordable[index])
                {
                    potionIndex = index;
                    inspectedPotion = null;
                }
                else inspectedPotion = index;
                Refresh();
            };
            button.MouseEntered += () => { inspectedPotion = index; Refresh(); };
            button.FocusEntered += () => { inspectedPotion = index; Refresh(); };
            void LeavePot()
            {
                if (button.IsHovered() || button.HasFocus()) return;
                if (inspectedPotion == index) inspectedPotion = null;
                Refresh();
            }
            button.MouseExited += LeavePot;
            button.FocusExited += LeavePot;
        }
        barUi.FinishButton.Pressed += () =>
        {
            if (!GodotObject.IsInstanceValid(screen) || !screen.IsInsideTree()) return;
            // Same native completion path as the back button: CardsSelected yields
            // empty, loop breaks, OnSelect returns completed > 0 (RestActionConsumed).
            if (CloseMethod is not null) CloseMethod.Invoke(screen, new object?[] { null });
            else NOverlayStack.Instance?.Remove(screen);
        };
        // Native grid recycles holders. Read the current CardModel in each callback.
        var hooked = new Dictionary<ulong, (Control Holder, Control? Hitbox, Callable Callable)>();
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
                var hitbox = holder.GetNodeOrNull<Control>("%Hitbox");
                var callable = Callable.From(Hover);
                holder.Connect(Control.SignalName.FocusEntered, callable);
                if (hitbox is not null) hitbox.Connect(Control.SignalName.MouseEntered, callable);
                else Compatibility.WarnOnce("picker-card-hitbox",
                    "卡牌节点缺少 %Hitbox", "鼠标悬停暂不切换药水；仍可点击预览与选择卡牌");
                hooked.Add(holder.GetInstanceId(), (holder, hitbox, callable));
            }
            UpdateFocusLinks(grid, barUi);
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
                if (GodotObject.IsInstanceValid(hook.Holder) &&
                    hook.Holder.IsConnected(Control.SignalName.FocusEntered, hook.Callable))
                    hook.Holder.Disconnect(Control.SignalName.FocusEntered, hook.Callable);
                if (hook.Hitbox is not null && GodotObject.IsInstanceValid(hook.Hitbox) &&
                    hook.Hitbox.IsConnected(Control.SignalName.MouseEntered, hook.Callable))
                    hook.Hitbox.Disconnect(Control.SignalName.MouseEntered, hook.Callable);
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
        string title = definition.Potion.Title.GetFormattedText();
        string costLine = SoakUiText.Get(SoakUiText.PotencyLineKey, ("cost", potency));
        string unupgraded = SoakUiText.Get(SoakUiText.UnupgradedKey);
        string upgraded = SoakUiText.Get(SoakUiText.UpgradedKey);
        return $"{title}\n{costLine}\n{unupgraded} ({trigger})：{definition.Effect}\n{upgraded} ({trigger})：{definition.EffectFor(true)}";
    }

    private sealed record BarAssets(Font Bold, Font Body, Texture2D Slab, Texture2D Slot, Texture2D Ring);

    private static BarAssets? LoadBarAssets()
    {
        try
        {
            var bold = ResourceLoader.Load<Font>(Compatibility.BoldFontPath);
            var body = ResourceLoader.Load<Font>(Compatibility.BodyFontPath);
            var slab = ResourceLoader.Load<Texture2D>(Compatibility.SlabPath);
            var slot = ResourceLoader.Load<Texture2D>(Compatibility.SlotPath);
            var ring = ResourceLoader.Load<Texture2D>(Compatibility.RingPath);
            if (bold is null) Compatibility.ReportMissingPickerResource(Compatibility.BoldFontPath);
            if (body is null) Compatibility.ReportMissingPickerResource(Compatibility.BodyFontPath);
            if (slab is null) Compatibility.ReportMissingPickerResource(Compatibility.SlabPath);
            if (slot is null) Compatibility.ReportMissingPickerResource(Compatibility.SlotPath);
            if (ring is null) Compatibility.ReportMissingPickerResource(Compatibility.RingPath);
            if (bold is null || body is null || slab is null || slot is null || ring is null) return null;
            return new(bold, body, slab, slot, ring);
        }
        catch (Exception ex)
        {
            Compatibility.WarnOnce("picker-load-assets",
                $"加载浸泡界面资源失败：{ex.GetType().Name}: {ex.Message}", Compatibility.PickerFallback);
            return null;
        }
    }

    // Native fallback: the screen already holds the first affordable potion's
    // enchantment, so the player can still soak that potion and cancel safely.
    private static async Task<(CardModel? Card, int PotionIndex)> PickNative(
        NDeckEnchantSelectScreen screen, int potionIndex)
    {
        if (screen.GetNodeOrNull<Control>("%BottomLabel") is { } bottom)
            bottom.Set("text", $"[center]{SoakUiText.Get(SoakUiText.FallbackTipKey)}[/center]");
        try
        {
            var selected = (await screen.CardsSelected()).SingleOrDefault();
            return (selected, selected is null ? -1 : potionIndex);
        }
        catch (OperationCanceledException)
        {
            return (null, -1);
        }
        finally
        {
            if (GodotObject.IsInstanceValid(screen) && screen.IsInsideTree() &&
                !screen.IsQueuedForDeletion()) NOverlayStack.Instance?.Remove(screen);
        }
    }

    private sealed class BarUi
    {
        public Label PotionName = null!;
        public Label Effect = null!;
        public List<Button> Buttons = null!;
        public List<bool> Affordable = null!;
        public Button FinishButton = null!;
        public List<Control> Focusables = null!;
        public Action<int, int?> UpdateVisuals = null!;
    }

    private static Control BuildBar(int completed, int capacity, int spent,
        IReadOnlyList<PotionModel> potions, float top, SoakBarMetrics metrics,
        BarAssets assets, out BarUi ui)
    {
        var boldFont = assets.Bold;
        var bodyFont = assets.Body;
        var slabTexture = assets.Slab;
        var slotTexture = assets.Slot;
        var ringTexture = assets.Ring;

        float half = metrics.BarWidth * 0.5f;
        var bar = new Control
        {
            Name = "PotionSoakBar", AnchorLeft = .5f, AnchorRight = .5f,
            OffsetLeft = -half, OffsetRight = half, OffsetTop = top, OffsetBottom = top + metrics.BarHeight,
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
        margin.AddThemeConstantOverride("margin_left", (int)metrics.MarginX);
        margin.AddThemeConstantOverride("margin_right", (int)metrics.MarginX);
        margin.AddThemeConstantOverride("margin_top", 14);
        margin.AddThemeConstantOverride("margin_bottom", 14);
        bar.AddChild(margin);
        var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", (int)metrics.RowGap);
        margin.AddChild(row);

        var scroll = new ScrollContainer
        {
            CustomMinimumSize = new Vector2(metrics.ScrollWidth, metrics.ScrollHeight),
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            FollowFocus = true,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Auto,
            VerticalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        row.AddChild(scroll);
        var icons = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        icons.AddThemeConstantOverride("separation", 8);
        scroll.AddChild(icons);
        var buttons = new List<Button>();
        var affordableList = new List<bool>();
        var rings = new List<NinePatchRect>();
        var outlines = new List<TextureRect>();
        foreach (var potion in potions)
        {
            int potency = CauldronRules.Potency(potion);
            bool affordable = potency <= capacity - spent;
            string insufficient = affordable ? "" :
                SoakUiText.Get(SoakUiText.NoPotencyKey, ("cost", potency), ("remaining", Math.Max(0, capacity - spent))) + "\n";
            // Never set Disabled: disabled buttons drop hover tooltips and gamepad focus.
            // Unaffordable slots stay focusable/hoverable with dimmed art and coral cost.
            var button = new Button
            {
                Name = "Potion" + buttons.Count,
                ToggleMode = true, CustomMinimumSize = new Vector2(62, 62),
                TooltipText = insufficient + Details(SoakCatalog.Find(potion)!, potency),
                Disabled = false,
                FocusMode = Control.FocusModeEnum.All,
            };
            button.AddThemeStyleboxOverride("normal", StoneSlot(slotTexture, affordable
                ? new Color(0.8f, 0.85f, 0.9f)
                : new Color(0.42f, 0.46f, 0.52f, 0.78f)));
            button.AddThemeStyleboxOverride("hover", StoneSlot(slotTexture, Colors.White));
            button.AddThemeStyleboxOverride("pressed", StoneSlot(slotTexture, new Color(1f, 0.92f, 0.78f)));
            button.AddThemeStyleboxOverride("hover_pressed", StoneSlot(slotTexture, new Color(1f, 0.96f, 0.85f)));
            button.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());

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

            var cost = Text(potency.ToString(), bodyFont, 15, affordable ? "#FFF6E2" : "#FF8A75");
            cost.AnchorLeft = 1; cost.AnchorRight = 1; cost.AnchorTop = 1; cost.AnchorBottom = 1;
            cost.OffsetLeft = -24; cost.OffsetRight = -4; cost.OffsetTop = -20; cost.OffsetBottom = -2;
            cost.HorizontalAlignment = HorizontalAlignment.Right;
            cost.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.85f));
            cost.AddThemeConstantOverride("outline_size", 6);
            button.AddChild(cost);

            icons.AddChild(button);
            buttons.Add(button);
            affordableList.Add(affordable);
            rings.Add(ring);
            outlines.Add(outline);
        }

        var info = new VBoxContainer
        {
            CustomMinimumSize = new Vector2(metrics.InfoMinWidth, 0),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        info.AddThemeConstantOverride("separation", 4);
        row.AddChild(info);
        var header = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        header.AddThemeConstantOverride("separation", 10);
        info.AddChild(header);
        header.AddChild(Text(SoakUiText.Get(SoakUiText.TitleKey), boldFont, 22, "#EFC851"));
        var potionName = Text("", boldFont, 18, "#D8C2F0");
        potionName.VerticalAlignment = VerticalAlignment.Center;
        header.AddChild(potionName);
        var budget = Text(SoakUiText.Get(SoakUiText.BudgetKey,
            ("spent", spent), ("capacity", capacity), ("completed", completed)), bodyFont, 16, "#D5CDBD");
        budget.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        budget.HorizontalAlignment = HorizontalAlignment.Right;
        budget.VerticalAlignment = VerticalAlignment.Center;
        header.AddChild(budget);

        var effect = Text("", bodyFont, 19, "#FFF6E2");
        effect.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        effect.MaxLinesVisible = 2;
        effect.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        effect.CustomMinimumSize = new Vector2(metrics.InfoMinWidth, 28);
        info.AddChild(effect);

        // Rightmost column: explicit finish button plus rest-action cost hint.
        var finishColumn = new VBoxContainer
        {
            CustomMinimumSize = new Vector2(metrics.FinishWidth, 0),
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        finishColumn.AddThemeConstantOverride("separation", 6);
        row.AddChild(finishColumn);
        var finishButton = new Button
        {
            Name = "FinishSoak",
            Text = SoakUiText.Get(SoakUiText.FinishKey),
            CustomMinimumSize = new Vector2(metrics.FinishWidth, 48),
            FocusMode = Control.FocusModeEnum.All,
            TooltipText = SoakUiText.Get(SoakUiText.FinishTipKey),
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        finishButton.AddThemeFontOverride("font", boldFont);
        finishButton.AddThemeFontSizeOverride("font_size", 19);
        finishButton.AddThemeColorOverride("font_color", new Color("#FFF6E2"));
        finishButton.AddThemeColorOverride("font_hover_color", Colors.White);
        finishButton.AddThemeColorOverride("font_pressed_color", new Color("#EFC851"));
        finishButton.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.6f));
        finishButton.AddThemeConstantOverride("outline_size", 6);
        finishButton.AddThemeStyleboxOverride("normal", StoneSlot(slotTexture, new Color(0.98f, 0.88f, 0.72f)));
        finishButton.AddThemeStyleboxOverride("hover", StoneSlot(slotTexture, new Color(1f, 0.95f, 0.84f)));
        finishButton.AddThemeStyleboxOverride("pressed", StoneSlot(slotTexture, new Color(0.86f, 0.72f, 0.5f)));
        finishButton.AddThemeStyleboxOverride("hover_pressed", StoneSlot(slotTexture, new Color(0.9f, 0.76f, 0.55f)));
        finishButton.AddThemeStyleboxOverride("focus", FocusOutline(ringTexture));
        finishColumn.AddChild(finishButton);
        bool consumesAction = SoakRestSiteOption.RestActionConsumed(completed);
        var finishHint = Text(SoakUiText.FinishHintFor(completed), bodyFont, 16,
            consumesAction ? "#F0B870" : "#C8C0B0");
        finishHint.HorizontalAlignment = HorizontalAlignment.Center;
        finishHint.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        finishHint.MaxLinesVisible = 2;
        finishHint.CustomMinimumSize = new Vector2(metrics.FinishWidth, 24);
        finishColumn.AddChild(finishHint);

        var focusables = new List<Control>(buttons) { finishButton };

        void UpdateVisuals(int selected, int? inspected)
        {
            for (int i = 0; i < buttons.Count; i++)
            {
                bool active = i == selected;
                bool hover = i == inspected || buttons[i].IsHovered() || buttons[i].HasFocus();
                rings[i].Visible = active || hover;
                rings[i].Modulate = active
                    ? new Color(0.94f, 0.78f, 0.32f, 0.95f)
                    : new Color(0.85f, 0.78f, 0.96f, 0.7f);
                outlines[i].Modulate = active
                    ? new Color(0.94f, 0.78f, 0.32f, 0.95f)
                    : hover ? new Color(0.78f, 0.60f, 0.95f, 0.85f)
                    : affordableList[i] ? new Color(0, 0, 0, 0.5f) : new Color(0.35f, 0.12f, 0.12f, 0.55f);
            }
        }

        ui = new BarUi
        {
            PotionName = potionName, Effect = effect,
            Buttons = buttons, Affordable = affordableList,
            FinishButton = finishButton, Focusables = focusables,
            UpdateVisuals = UpdateVisuals
        };
        return bar;
    }

    // Mirrors NDeckViewScreen's sorter-to-grid focus links: Down from any bar
    // control focuses the grid's preferred card; Up from the top card row focuses
    // the nearest potion slot (or Finish) so gamepad users never get stranded.
    private static void UpdateFocusLinks(NCardGrid grid, BarUi barUi)
    {
        var focusables = barUi.Focusables;
        if (focusables.Count == 0) return;
        if (grid.GetTopRowOfCardNodes() is not { } topRowNodes) return;
        var topRow = topRowNodes.ToList();
        if (topRow.Count == 0 || !GodotObject.IsInstanceValid(topRow[0]) || !topRow[0].IsInsideTree()) return;
        Control cardTarget = topRow[0];
        foreach (var control in focusables)
        {
            if (!GodotObject.IsInstanceValid(control)) continue;
            var path = cardTarget.GetPath();
            if (control.FocusNeighborBottom != path) control.FocusNeighborBottom = path;
        }
        foreach (var holder in topRow)
        {
            if (holder is null || !GodotObject.IsInstanceValid(holder) || !holder.IsInsideTree()) continue;
            Control best = focusables[0];
            float bestDist = float.MaxValue;
            foreach (var candidate in focusables)
            {
                if (!GodotObject.IsInstanceValid(candidate)) continue;
                float dx = Math.Abs(candidate.GlobalPosition.X - holder.GlobalPosition.X);
                if (dx < bestDist) { bestDist = dx; best = candidate; }
            }
            var topPath = best.GetPath();
            if (holder.FocusNeighborTop != topPath) holder.FocusNeighborTop = topPath;
        }
    }

    private static void WireBarFocus(BarUi ui)
    {
        // Focus paths require the bar to be attached to the scene tree first.
        for (int i = 0; i < ui.Buttons.Count; i++)
        {
            ui.Buttons[i].FocusNeighborLeft = (i > 0 ? ui.Buttons[i - 1] : ui.Buttons[i]).GetPath();
            ui.Buttons[i].FocusNeighborRight =
                (i < ui.Buttons.Count - 1 ? ui.Buttons[i + 1] : ui.FinishButton).GetPath();
            ui.Buttons[i].FocusNeighborTop = ui.Buttons[i].GetPath();
        }
        ui.FinishButton.FocusNeighborLeft =
            (ui.Buttons.Count > 0 ? ui.Buttons[^1] : ui.FinishButton).GetPath();
        ui.FinishButton.FocusNeighborRight = ui.FinishButton.GetPath();
        ui.FinishButton.FocusNeighborTop = ui.FinishButton.GetPath();
    }

    private static StyleBoxTexture FocusOutline(Texture2D ringTexture) => new()
    {
        Texture = ringTexture,
        TextureMarginLeft = 30, TextureMarginTop = 20,
        TextureMarginRight = 30, TextureMarginBottom = 20,
        ContentMarginLeft = 2, ContentMarginTop = 2,
        ContentMarginRight = 2, ContentMarginBottom = 2,
        ModulateColor = new Color(0.94f, 0.78f, 0.32f, 0.95f)
    };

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
