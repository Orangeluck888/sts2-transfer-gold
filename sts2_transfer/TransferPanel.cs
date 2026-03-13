using System;
using System.Linq;
using Godot;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect;
using MegaCrit.Sts2.Core.Platform;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Entities.Players;

namespace Transfer;

public partial class TransferPanel : CanvasLayer
{
    const int MaxInputLength = 100;
    const float NotificationDuration = 3f;
    const float TopOffset = 50f;
    const float Margin = 30f;

    static readonly Color BgColor = new(0.05f, 0.05f, 0.1f, 0.85f);
    static readonly Color SuccessColor = new(0.2f, 0.8f, 0.3f);
    static readonly Color ErrorColor = new(0.9f, 0.3f, 0.3f);

    Control _root = null!;
    PanelContainer _inputPanel = null!;
    LineEdit _commandInput = null!;
    Label _notificationLabel = null!;

    bool _inputActive;
    INetGameService? _netService;
    bool _handlerRegistered;
    NCharacterSelectScreen? _cachedCharScreen;
    float _notificationTimer;

    public override void _Ready()
    {
        Layer = 101;
        BuildUi();
        HideInput();
        HideNotification();
        ManageNetworkLifecycle();
    }

    public override void _ExitTree()
    {
        UnregisterHandler();
    }

    public override void _Process(double delta)
    {
        ManageNetworkLifecycle();

        if (_notificationTimer > 0)
        {
            _notificationTimer -= (float)delta;
            if (_notificationTimer <= 0)
                HideNotification();
        }
    }

    public override void _Input(InputEvent evt)
    {
        if (evt is not InputEventKey { Pressed: true } key)
            return;

        if (_inputActive)
        {
            if (key.Keycode == Key.Escape)
            {
                CloseInput();
                GetViewport().SetInputAsHandled();
            }
            else if (key.Keycode == Key.Enter || key.Keycode == Key.KpEnter)
            {
                ProcessCommand();
                CloseInput();
                GetViewport().SetInputAsHandled();
            }
            return;
        }

        if (key.Keycode == Key.T && !key.AltPressed && !key.CtrlPressed && !key.ShiftPressed)
        {
            var focused = GetViewport().GuiGetFocusOwner();
            if (focused is TextEdit or LineEdit)
                return;

            OpenInput();
            GetViewport().SetInputAsHandled();
        }
    }

    void BuildUi()
    {
        _root = new Control
        {
            Name = "TransferRoot",
            AnchorsPreset = (int)Control.LayoutPreset.FullRect,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        AddChild(_root);

        _inputPanel = new PanelContainer
        {
            Name = "InputPanel",
            Visible = false
        };
        ApplyPanelStyle(_inputPanel, BgColor, 6);
        _root.AddChild(_inputPanel);

        var vbox = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        vbox.AddThemeConstantOverride("separation", 4);
        _inputPanel.AddChild(vbox);

        var helpLabel = new Label
        {
            Text = "转账命令: /transfer <金额> <玩家名>",
            HorizontalAlignment = HorizontalAlignment.Center
        };
        helpLabel.AddThemeColorOverride("font_color", new Color(0.7f, 0.7f, 0.8f));
        helpLabel.AddThemeFontSizeOverride("font_size", 14);
        vbox.AddChild(helpLabel);

        _commandInput = new LineEdit
        {
            Name = "CommandInput",
            PlaceholderText = "/transfer 100 玩家名",
            MaxLength = MaxInputLength,
            CaretBlink = true,
            ContextMenuEnabled = false,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        ApplyInputStyle(_commandInput);
        vbox.AddChild(_commandInput);

        PositionInputPanel();

        _notificationLabel = new Label
        {
            Name = "NotificationLabel",
            HorizontalAlignment = HorizontalAlignment.Center,
            Visible = false
        };
        _notificationLabel.AddThemeFontSizeOverride("font_size", 18);
        _root.AddChild(_notificationLabel);
    }

    void PositionInputPanel()
    {
        var viewport = GetViewport().GetVisibleRect().Size;
        float panelWidth = 400f;
        _inputPanel.Position = new Vector2(
            (viewport.X - panelWidth) / 2,
            TopOffset
        );
        _inputPanel.CustomMinimumSize = new Vector2(panelWidth, 0);
    }

    static void ApplyPanelStyle(PanelContainer panel, Color bgColor, int cornerRadius)
    {
        var style = new StyleBoxFlat
        {
            BgColor = bgColor,
            CornerRadiusTopLeft = cornerRadius,
            CornerRadiusTopRight = cornerRadius,
            CornerRadiusBottomLeft = cornerRadius,
            CornerRadiusBottomRight = cornerRadius,
            ContentMarginLeft = 12,
            ContentMarginRight = 12,
            ContentMarginTop = 8,
            ContentMarginBottom = 8
        };
        panel.AddThemeStyleboxOverride("panel", style);
    }

    void ApplyInputStyle(LineEdit input)
    {
        var normal = new StyleBoxFlat
        {
            BgColor = new Color(0f, 0f, 0f, 0.3f),
            CornerRadiusTopLeft = 4,
            CornerRadiusTopRight = 4,
            CornerRadiusBottomLeft = 4,
            CornerRadiusBottomRight = 4,
            BorderColor = new Color(0.3f, 0.35f, 0.5f, 0.6f),
            BorderWidthBottom = 1,
            BorderWidthTop = 1,
            BorderWidthLeft = 1,
            BorderWidthRight = 1,
            ContentMarginLeft = 8,
            ContentMarginRight = 8,
            ContentMarginTop = 4,
            ContentMarginBottom = 4
        };
        input.AddThemeStyleboxOverride("normal", normal);
        input.AddThemeStyleboxOverride("focus", normal);
        input.AddThemeColorOverride("font_color", Colors.White);
        input.AddThemeColorOverride("font_placeholder_color", new Color(0.55f, 0.55f, 0.65f));
        input.AddThemeFontSizeOverride("font_size", 16);
    }

    void OpenInput()
    {
        _inputActive = true;
        _inputPanel.Visible = true;
        _commandInput.Text = string.Empty;
        _commandInput.CallDeferred(Control.MethodName.GrabFocus);
    }

    void CloseInput()
    {
        _inputActive = false;
        _commandInput.ReleaseFocus();
        HideInput();
    }

    void HideInput()
    {
        _inputPanel.Visible = false;
    }

    void ProcessCommand()
    {
        string cmd = _commandInput.Text.Trim();
        if (string.IsNullOrEmpty(cmd))
            return;

        if (!cmd.StartsWith("/transfer", StringComparison.OrdinalIgnoreCase))
        {
            ShowNotification("命令格式错误！使用: /transfer <金额> <玩家名>", ErrorColor);
            return;
        }

        var parts = cmd.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 3)
        {
            ShowNotification("参数不足！使用: /transfer <金额> <玩家名>", ErrorColor);
            return;
        }

        if (!int.TryParse(parts[1], out int amount) || amount <= 0)
        {
            ShowNotification("金额必须是正整数！", ErrorColor);
            return;
        }

        string targetName = string.Join(" ", parts.Skip(2));
        ExecuteTransfer(amount, targetName);
    }

    void ExecuteTransfer(int amount, string targetName)
    {
        try
        {
            var runState = RunManager.Instance?.DebugOnlyGetState();
            if (runState is null)
            {
                ShowNotification("当前不在游戏中！", ErrorColor);
                return;
            }

            ulong localId = GetLocalPlayerId();
            var localPlayer = runState.Players.FirstOrDefault(p => p.NetId == localId);
            
            if (localPlayer is null)
            {
                ShowNotification("找不到本地玩家！", ErrorColor);
                return;
            }

            if (localPlayer.Gold < amount)
            {
                ShowNotification($"金币不足！当前: {localPlayer.Gold}", ErrorColor);
                return;
            }

            var targetPlayer = runState.Players.FirstOrDefault(p => 
                GetPlayerName(p.NetId).Equals(targetName, StringComparison.OrdinalIgnoreCase));

            if (targetPlayer is null)
            {
                ShowNotification($"找不到玩家: {targetName}", ErrorColor);
                return;
            }

            if (targetPlayer.NetId == localId)
            {
                ShowNotification("不能给自己转账！", ErrorColor);
                return;
            }

            localPlayer.Gold -= amount;

            if (_netService is not null)
            {
                _netService.SendMessage(new TransferMessage 
                { 
                    targetPlayerId = targetPlayer.NetId,
                    amount = amount 
                });
            }
            else
            {
                targetPlayer.Gold += amount;
            }

            ShowNotification($"成功转账 {amount} 金币给 {targetName}！", SuccessColor);
            Log.Info($"Transferred {amount} gold to {targetName}");
        }
        catch (Exception ex)
        {
            ShowNotification($"转账失败: {ex.Message}", ErrorColor);
            Log.Error($"Transfer error: {ex}");
        }
    }

    void HandleTransferMessage(TransferMessage message, ulong senderId)
    {
        CallDeferred(MethodName.DeferredHandleTransfer, (long)senderId, (long)message.targetPlayerId, message.amount);
    }

    void DeferredHandleTransfer(long senderId, long targetId, int amount)
    {
        try
        {
            var runState = RunManager.Instance?.DebugOnlyGetState();
            if (runState is null) return;

            var targetPlayer = runState.Players.FirstOrDefault(p => p.NetId == (ulong)targetId);
            if (targetPlayer is not null)
            {
                targetPlayer.Gold += amount;
                
                ulong localId = GetLocalPlayerId();
                if ((ulong)targetId == localId)
                {
                    string senderName = GetPlayerName((ulong)senderId);
                    ShowNotification($"收到 {senderName} 转账的 {amount} 金币！", SuccessColor);
                }
            }
        }
        catch (Exception ex)
        {
            Log.Error($"Handle transfer error: {ex}");
        }
    }

    void ShowNotification(string text, Color color)
    {
        _notificationLabel.Text = text;
        _notificationLabel.AddThemeColorOverride("font_color", color);
        _notificationLabel.Visible = true;
        
        var viewport = GetViewport().GetVisibleRect().Size;
        _notificationLabel.Position = new Vector2(
            (viewport.X - _notificationLabel.Size.X) / 2,
            viewport.Y - 150
        );
        
        _notificationTimer = NotificationDuration;
    }

    void HideNotification()
    {
        _notificationLabel.Visible = false;
    }

    void ManageNetworkLifecycle()
    {
        var available = TryGetNetService();

        if (available is not null && !_handlerRegistered)
        {
            RegisterHandler(available);
        }
        else if (available is not null && _handlerRegistered && available != _netService)
        {
            UnregisterHandler();
            RegisterHandler(available);
        }
        else if (available is null && _handlerRegistered)
        {
            UnregisterHandler();
        }
    }

    void RegisterHandler(INetGameService netService)
    {
        _netService = netService;
        _netService.RegisterMessageHandler<TransferMessage>(HandleTransferMessage);
        _handlerRegistered = true;
        Log.Debug("Transfer handler registered");
    }

    void UnregisterHandler()
    {
        if (_handlerRegistered && _netService is not null)
        {
            try { _netService.UnregisterMessageHandler<TransferMessage>(HandleTransferMessage); }
            catch { }
        }
        _netService = null;
        _handlerRegistered = false;
        _cachedCharScreen = null;
        Log.Debug("Transfer handler unregistered");
    }

    INetGameService? TryGetNetService()
    {
        var rm = RunManager.Instance;
        if (rm is not null && rm.IsInProgress
            && rm.NetService?.Type.IsMultiplayer() == true
            && rm.NetService.IsConnected)
            return rm.NetService;

        var charScreen = FindCharacterSelectScreenCached();
        if (charScreen?.Lobby?.NetService is { } lobbyNet
            && lobbyNet.Type.IsMultiplayer()
            && lobbyNet.IsConnected)
            return lobbyNet;

        return null;
    }

    NCharacterSelectScreen? FindCharacterSelectScreenCached()
    {
        if (_cachedCharScreen is not null
            && GodotObject.IsInstanceValid(_cachedCharScreen)
            && _cachedCharScreen.IsInsideTree())
            return _cachedCharScreen;

        var game = NGame.Instance;
        if (game is null) return null;
        var scene = game.RootSceneContainer?.CurrentScene;
        if (scene is null) return null;

        _cachedCharScreen = FindChildOfType<NCharacterSelectScreen>(scene);
        return _cachedCharScreen;
    }

    static T? FindChildOfType<T>(Node root) where T : class
    {
        foreach (var child in root.GetChildren())
        {
            if (child is T match)
                return match;
            var found = FindChildOfType<T>(child);
            if (found is not null)
                return found;
        }
        return null;
    }

    static ulong GetLocalPlayerId()
    {
        try
        {
            return PlatformUtil.GetLocalPlayerId(PlatformUtil.PrimaryPlatform);
        }
        catch
        {
            return 0;
        }
    }

    string GetPlayerName(ulong playerId)
    {
        if (_netService is null)
            return playerId.ToString();

        try
        {
            return PlatformUtil.GetPlayerName(_netService.Platform, playerId);
        }
        catch
        {
            return playerId.ToString();
        }
    }
}
