namespace MicMute.Core.Hotkeys;

/// <summary>
/// The names printed on controller buttons, per brand. PlayStation's face buttons are shapes; their
/// names here are the words people use for them, and the settings window draws the shapes.
/// </summary>
public static class GamepadLabels
{
    /// <summary>A short label for a button, e.g. "RB", "R1", "ZR" or "A".</summary>
    public static string Label(Key key, GamepadLayout layout) => layout switch
    {
        GamepadLayout.PlayStation => PlayStation(key),
        GamepadLayout.Nintendo => Nintendo(key),
        GamepadLayout.Xbox => Xbox(key),
        _ => Generic(key),
    };

    /// <summary>The brand's name, for the controllers page.</summary>
    public static string LayoutName(GamepadLayout layout) => layout switch
    {
        GamepadLayout.Xbox => "Xbox",
        GamepadLayout.PlayStation => "PlayStation",
        GamepadLayout.Nintendo => "Nintendo",
        _ => "Generic",
    };

    private static string Xbox(Key key) => key switch
    {
        Key.GamepadSouth => "A",
        Key.GamepadEast => "B",
        Key.GamepadWest => "X",
        Key.GamepadNorth => "Y",
        Key.GamepadLeftShoulder => "LB",
        Key.GamepadRightShoulder => "RB",
        Key.GamepadLeftTrigger => "LT",
        Key.GamepadRightTrigger => "RT",
        Key.GamepadLeftStick => "LS",
        Key.GamepadRightStick => "RS",
        Key.GamepadBack => "View",
        Key.GamepadStart => "Menu",
        Key.GamepadGuide => "Xbox",
        Key.GamepadMisc => "Share",
        _ => Shared(key),
    };

    private static string PlayStation(Key key) => key switch
    {
        Key.GamepadSouth => "Cross",
        Key.GamepadEast => "Circle",
        Key.GamepadWest => "Square",
        Key.GamepadNorth => "Triangle",
        Key.GamepadLeftShoulder => "L1",
        Key.GamepadRightShoulder => "R1",
        Key.GamepadLeftTrigger => "L2",
        Key.GamepadRightTrigger => "R2",
        Key.GamepadLeftStick => "L3",
        Key.GamepadRightStick => "R3",
        Key.GamepadBack => "Create",
        Key.GamepadStart => "Options",
        Key.GamepadGuide => "PS",
        Key.GamepadTouchpad => "Touchpad",
        Key.GamepadMisc => "Mute",
        _ => Shared(key),
    };

    private static string Nintendo(Key key) => key switch
    {
        Key.GamepadSouth => "B",
        Key.GamepadEast => "A",
        Key.GamepadWest => "Y",
        Key.GamepadNorth => "X",
        Key.GamepadLeftShoulder => "L",
        Key.GamepadRightShoulder => "R",
        Key.GamepadLeftTrigger => "ZL",
        Key.GamepadRightTrigger => "ZR",
        Key.GamepadLeftStick => "LS",
        Key.GamepadRightStick => "RS",
        Key.GamepadBack => "−",
        Key.GamepadStart => "+",
        Key.GamepadGuide => "Home",
        Key.GamepadMisc => "Capture",
        _ => Shared(key),
    };

    // Most third-party controllers copy the Xbox names.
    private static string Generic(Key key) => key switch
    {
        Key.GamepadBack => "Back",
        Key.GamepadStart => "Start",
        Key.GamepadGuide => "Guide",
        _ => Xbox(key),
    };

    private static string Shared(Key key) => key switch
    {
        Key.GamepadDpadUp => "D-pad Up",
        Key.GamepadDpadDown => "D-pad Down",
        Key.GamepadDpadLeft => "D-pad Left",
        Key.GamepadDpadRight => "D-pad Right",
        Key.GamepadTouchpad => "Touchpad",
        Key.GamepadMisc => "Misc",
        Key.GamepadPaddle1 => "P1",
        Key.GamepadPaddle2 => "P2",
        Key.GamepadPaddle3 => "P3",
        Key.GamepadPaddle4 => "P4",
        _ => key.ToString(),
    };
}