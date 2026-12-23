using System.Runtime.InteropServices;

namespace KeybindEditor.App.Input;

public interface IGamepad
{
    /// <summary>押しているボタン（<c>GamepadElement</c> の番号）。コントローラーが無ければ null。</summary>
    IReadOnlySet<int>? Pressed();
}

/// <summary>Xbox 互換のコントローラーを XInput で読む。</summary>
public sealed class XInputGamepad : IGamepad
{
    private const int MaxControllers = 4;

    /// <summary>XInput の <c>XINPUT_GAMEPAD_TRIGGER_THRESHOLD</c></summary>
    private const byte TriggerThreshold = 30;

    // XINPUT_GAMEPAD_* のビット → GamepadElement
    private static readonly (ushort Mask, int Element)[] Buttons =
    [
        (0x0001, 23), (0x0002, 24), (0x0004, 25), (0x0008, 26), (0x0010, 14), (0x0020, 13), (0x0040, 19), (0x0080, 20),
        (0x0100, 17), (0x0200, 18), (0x1000, 7), (0x2000, 8), (0x4000, 10), (0x8000, 11),
    ];

    public IReadOnlySet<int>? Pressed()
    {
        if (!OperatingSystem.IsWindows()) return null;
        HashSet<int>? pressed = null;
        for (var index = 0; index < MaxControllers; index++)
        {
            if (XInputGetState(index, out var state) != 0) continue;
            pressed ??= [];
            foreach (var (mask, element) in Buttons)
            {
                if ((state.Buttons & mask) != 0) pressed.Add(element);
            }
            if (state.LeftTrigger > TriggerThreshold) pressed.Add(5);
            if (state.RightTrigger > TriggerThreshold) pressed.Add(6);
        }
        return pressed;
    }

    [DllImport("xinput1_4.dll")]
    private static extern uint XInputGetState(int index, out XInputState state);

    [StructLayout(LayoutKind.Sequential)]
    private struct XInputState
    {
        public uint PacketNumber;
        public ushort Buttons;
        public byte LeftTrigger;
        public byte RightTrigger;
        public short LeftX;
        public short LeftY;
        public short RightX;
        public short RightY;
    }
}
