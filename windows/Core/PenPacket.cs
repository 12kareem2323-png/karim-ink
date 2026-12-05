namespace KarimEldamatyWindows;

internal enum TiltUnit { Range, Degrees, Radians }

/// <summary>Ink values shared by calibration, status and persisted samples.</summary>
internal readonly record struct PenPacket(double? Pressure, double TiltX, double TiltY)
{
    public static double? NormalizePressure(bool reported, double value) =>
        reported && double.IsFinite(value) ? Math.Clamp(value, 0, 1) : null;

    public static double NormalizeTilt(int value, int minimum, int maximum, double resolution, TiltUnit unit)
    {
        if (double.IsFinite(resolution) && resolution > 0)
        {
            if (unit == TiltUnit.Degrees) return Math.Clamp(value / resolution / 90, -1, 1);
            if (unit == TiltUnit.Radians) return Math.Clamp(value / resolution / (Math.PI / 2), -1, 1);
        }
        double range = maximum - (double)minimum;
        return range > 0 ? Math.Clamp((value - minimum) / range * 2 - 1, -1, 1) : 0;
    }

    public InkPoint ToInkPoint(double x, double y, string? deviceKey) => new(x, y, Pressure ?? 1)
    {
        RawPressure = Pressure, TiltX = TiltX, TiltY = TiltY, InputDeviceKey = deviceKey
    };
}
