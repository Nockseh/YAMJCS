// Custom settings types since categories and keybind settings aren't supported anymore
#if CLIENT
using System.Globalization;
using Microsoft.Xna.Framework.Input;
#endif

namespace YAMJCS;

#if CLIENT

internal class KeybindSetting : StringSetting {
    private const string MousePrefix = "Mouse.";

    // Same proportions the built-in setting types use
    private static readonly Vector2 FrameSize = new Vector2(1f, 0.12f);
    private static readonly Vector2 LabelSize = new Vector2(1f, 0.35f);
    private static readonly Vector2 ControlSize = new Vector2(1f, 0.65f);
    
    private GUIButton? captureButton;
    private bool awaitingInput;

    internal KeybindSetting (
        Identifier identifier,
        KeyOrMouse defaultValue,
        LocalizedString label
    ) : base(identifier, Serialize(defaultValue), label) {}

    internal KeyOrMouse Binding {
        get {
            KeyOrMouse? stored = Deserialize(Value);
            if (stored is not null) {
                return stored;
            }

            KeyOrMouse? fallback = Deserialize(DefaultValue);
            if (fallback is not null) {
                return fallback;
            }

            return new KeyOrMouse(Keys.None);
        }
    }

    public override void CreateUI() {
        // AddUI() reparents MainUI into the settings panel
        MainUI = new GUIFrame(new RectTransform(FrameSize, parent: null), style: null);

        GUILayoutGroup layout = new GUILayoutGroup(new RectTransform(Vector2.One, MainUI.RectTransform));

        GUITextBlock label = new GUITextBlock(new RectTransform(LabelSize, layout.RectTransform), (RichString)Label);

        captureButton = new GUIButton (
            new RectTransform(ControlSize, layout.RectTransform),
            Binding.Name,
            Alignment.Center,
            "GUITextBoxNoIcon"
        );

        LocalizedString? tooltip = ToolTip;
        if (tooltip is not null) { captureButton.ToolTip = (RichString)tooltip; }

        captureButton.OnClicked = OnCaptureButtonClicked;
        captureButton.OnAddedToGUIUpdateList = RefreshCaption;
        awaitingInput = false;

        //custom component for OnUpdate
        var customComponent = new GUICustomComponent (
            new RectTransform(Vector2.Zero, layout.RectTransform),
            onDraw: null,
            onUpdate: PollForBinding
        );
    }

    // GUIButton.OnClickedHandler(GUIButton, object) -> bool
    private bool OnCaptureButtonClicked(GUIButton button, object userData) {
        if (awaitingInput) {
            CancelCapture();
        } else {
            BeginCapture();
        }

        return true;
    }

    // GUICustomComponent.onUpdate = Action<float, GUICustomComponent>
    private void PollForBinding(float deltaTime, GUICustomComponent component) {
        if (!awaitingInput) {
            return;
        }

        Keys[] pressedKeys = PlayerInput.GetKeyboardState.GetPressedKeys();
        if (pressedKeys.Length > 0) {
            if (pressedKeys.Contains(Keys.Escape)) {
                CancelCapture();
            } else {
                CommitCapture(new KeyOrMouse(pressedKeys[0]));
            }

            return;
        }
        
        if (PlayerInput.SecondaryMouseButtonClicked()) {
            CommitCapture(new KeyOrMouse(MouseButton.SecondaryMouse));
        } else if (PlayerInput.MidButtonClicked()) {
            CommitCapture(new KeyOrMouse(MouseButton.MiddleMouse));
        } else if (PlayerInput.Mouse4ButtonClicked()) {
            CommitCapture(new KeyOrMouse(MouseButton.MouseButton4));
        } else if (PlayerInput.Mouse5ButtonClicked()) {
            CommitCapture(new KeyOrMouse(MouseButton.MouseButton5));
        }
    }
    
    // GUIComponent.OnAddedToGUIUpdateList = Action<GUIComponent>
    private void RefreshCaption(GUIComponent component) {
        if (awaitingInput || captureButton is null) {
            return;
        }

        KeyOrMouse? pending = Deserialize(PendingValue);
        if (pending is not null) {
            captureButton.Text = pending.Name;
        } else {
            captureButton.Text = Binding.Name;
        }
    }

    private void BeginCapture() {
        awaitingInput = true;
        if (captureButton is not null) {
            captureButton.Selected = true;
        }
    }

    private void CancelCapture() {
        awaitingInput = false;
        if (captureButton is not null) {
            captureButton.Selected = false;
        }
    }

    private void CommitCapture(KeyOrMouse captured) {
        PendingValue = Serialize(captured);
        if (captureButton is not null) {
            captureButton.Text = captured.Name;
        }

        CancelCapture();
    }
    
    private static string Serialize(KeyOrMouse binding) {
        if (binding.MouseButton == MouseButton.None) {
            return binding.Key.ToString();
        } else {
            return MousePrefix + binding.MouseButton;
        }
    }

    internal static KeyOrMouse? Deserialize(string? stored) {
        if (string.IsNullOrWhiteSpace(stored)) {
            return null;
        }

        //mouse button
        if (stored.StartsWith(MousePrefix)) {
            string buttonName = stored.Substring(MousePrefix.Length);
            if (Enum.TryParse<MouseButton>(buttonName, ignoreCase: true, out MouseButton button)) {
                return new KeyOrMouse(button);
            }

            return null;
        }
        
        //key
        if (Enum.TryParse<Keys>(stored, ignoreCase: true, out Keys key)) {
            return new KeyOrMouse(key);
        }

        return null;
    }
}

internal class ColorSetting : StringSetting {
    private readonly Color defaultColor;

    private string? cachedText;
    private Color cachedColor;
    
    internal ColorSetting (
        Identifier identifier,
        Color defaultValue,
        LocalizedString label
    ) : base ( identifier, ToHex(defaultValue), label) {
        defaultColor = defaultValue;
        cachedColor = defaultValue;
        MaxSize = 9; // #RRGGBBAA
    }
    
    internal Color Color {
        get {
            string text = Value;
            if (!string.Equals(text, cachedText)) {
                cachedText = text;
                cachedColor = TryParse(text) ?? defaultColor;
            }
            return cachedColor;
        }
    }
    
    private static string ToHex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}{c.A:X2}";

    // accepts RRGGBB or RRGGBBAA with/without #
    private static Color? TryParse(string? text) {
        if (text is null) return null;
        
        string hexCode = text.Trim();
        if (hexCode.StartsWith('#')) hexCode = hexCode.Substring(1);
        if (hexCode.Length != 6 && hexCode.Length != 8) return null;
        if (hexCode.Length == 6) hexCode += "FF";

        NumberStyles hexStyle = NumberStyles.AllowHexSpecifier;
        byte red, green, blue, alpha;
        if (!byte.TryParse(hexCode.Substring(0, 2), hexStyle, null, out red)) return null;
        if (!byte.TryParse(hexCode.Substring(2, 2), hexStyle, null, out green)) return null;
        if (!byte.TryParse(hexCode.Substring(4, 2), hexStyle, null, out blue)) return null;
        if (!byte.TryParse(hexCode.Substring(6, 2), hexStyle, null, out alpha)) return null;
        
        return new Color(red, green, blue, alpha);
    }
}
#endif