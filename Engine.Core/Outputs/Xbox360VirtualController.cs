using Engine.Core.State;
using Nefarius.ViGEm.Client;
using Nefarius.ViGEm.Client.Targets;
using Nefarius.ViGEm.Client.Targets.Xbox360;

namespace Engine.Core.Output;

public sealed class Xbox360VirtualController : IVirtualController
{
    private readonly ViGEmClient _client;
    private readonly IXbox360Controller _pad;
    private bool _connected;
    private bool _disposed;

    public event Action<byte, byte>? RumbleRequested;

    public Xbox360VirtualController()
    {
        _client = new ViGEmClient(); // falla aquí si ViGEmBus no está instalado
        _pad = _client.CreateXbox360Controller();
        _pad.AutoSubmitReport = false; // llenamos todo y mandamos UN solo informe por cuadro
        _pad.FeedbackReceived += (_, e) => RumbleRequested?.Invoke(e.LargeMotor, e.SmallMotor);
    }

    public void Connect()
    {
        _pad.Connect();
        _connected = true;
    }

    public void Submit(in ControllerState s)
    {
        _pad.SetAxisValue(Xbox360Axis.LeftThumbX, ToAxis(s.LeftX));
        _pad.SetAxisValue(Xbox360Axis.LeftThumbY, ToAxis(s.LeftY));
        _pad.SetAxisValue(Xbox360Axis.RightThumbX, ToAxis(s.RightX));
        _pad.SetAxisValue(Xbox360Axis.RightThumbY, ToAxis(s.RightY));

        _pad.SetSliderValue(Xbox360Slider.LeftTrigger, ToTrigger(s.L2));
        _pad.SetSliderValue(Xbox360Slider.RightTrigger, ToTrigger(s.R2));

        ControllerButtons b = s.Buttons;
        _pad.SetButtonState(Xbox360Button.A, Has(b, ControllerButtons.Cross));
        _pad.SetButtonState(Xbox360Button.B, Has(b, ControllerButtons.Circle));
        _pad.SetButtonState(Xbox360Button.X, Has(b, ControllerButtons.Square));
        _pad.SetButtonState(Xbox360Button.Y, Has(b, ControllerButtons.Triangle));
        _pad.SetButtonState(Xbox360Button.LeftShoulder, Has(b, ControllerButtons.L1));
        _pad.SetButtonState(Xbox360Button.RightShoulder, Has(b, ControllerButtons.R1));
        _pad.SetButtonState(Xbox360Button.Back, Has(b, ControllerButtons.Share));
        _pad.SetButtonState(Xbox360Button.Start, Has(b, ControllerButtons.Options));
        _pad.SetButtonState(Xbox360Button.LeftThumb, Has(b, ControllerButtons.L3));
        _pad.SetButtonState(Xbox360Button.RightThumb, Has(b, ControllerButtons.R3));
        _pad.SetButtonState(Xbox360Button.Guide, Has(b, ControllerButtons.PS));
        _pad.SetButtonState(Xbox360Button.Up, Has(b, ControllerButtons.DPadUp));
        _pad.SetButtonState(Xbox360Button.Down, Has(b, ControllerButtons.DPadDown));
        _pad.SetButtonState(Xbox360Button.Left, Has(b, ControllerButtons.DPadLeft));
        _pad.SetButtonState(Xbox360Button.Right, Has(b, ControllerButtons.DPadRight));

        _pad.SubmitReport();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        try { if (_connected) _pad.Disconnect(); }
        catch { /* si el bus ya se cerró, no hay nada que hacer */ }

        _client.Dispose();
    }

    private static bool Has(ControllerButtons buttons, ControllerButtons flag) => (buttons & flag) != 0;

    private static short ToAxis(float v) => (short)Math.Clamp((int)MathF.Round(v * 32767f), -32767, 32767);

    private static byte ToTrigger(float v) => (byte)Math.Clamp((int)MathF.Round(v * 255f), 0, 255);
}