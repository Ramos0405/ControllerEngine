namespace Engine.Core.Parsing;

/// <summary>CRC-32 estándar. Sony antepone un byte según el sentido: 0xA1 (mando a PC) o 0xA2 (PC a mando).</summary>
public static class Crc32
{
    public const byte InputSeed = 0xA1;
    public const byte OutputSeed = 0xA2;

    private static readonly uint[] Table = BuildTable();

    public static uint Compute(byte seed, ReadOnlySpan<byte> data)
    {
        uint crc = Step(0xFFFFFFFF, seed);
        foreach (byte b in data) crc = Step(crc, b);
        return ~crc;
    }

    private static uint Step(uint crc, byte b) => (crc >> 8) ^ Table[(byte)(crc ^ b)];

    private static uint[] BuildTable()
    {
        var table = new uint[256];
        for (uint i = 0; i < 256; i++)
        {
            uint c = i;
            for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1;
            table[i] = c;
        }
        return table;
    }
}
