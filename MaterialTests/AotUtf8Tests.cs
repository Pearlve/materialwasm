using System.Runtime.InteropServices;
using MaterialWasm;

namespace MaterialTests;

/// <summary>
/// The ahead-of-time DOM writer makes short strings on the stack and copies
/// only their UTF-8 bytes, so a short ASCII or non-ASCII string cannot throw at
/// startup.
/// </summary>
public sealed class AotUtf8Tests
{
    [Fact]
    public unsafe void ShortAsciiAndNonAsciiStringsWriteExactUtf8()
    {
        AssertEncoded("Save", new byte[] { 0x53, 0x61, 0x76, 0x65 });
        AssertEncoded("Café 日本", new byte[]
        {
            0x43, 0x61, 0x66, 0xC3, 0xA9, 0x20,
            0xE6, 0x97, 0xA5, 0xE6, 0x9C, 0xAC,
        });
    }

    private static unsafe void AssertEncoded(string text, byte[] expected)
    {
        var pointer = AotUtf8.Encode(text);
        try
        {
            var length = 0;
            while (pointer[length] != 0) length++;

            var actual = new byte[length];
            for (var i = 0; i < length; i++) actual[i] = pointer[i];

            Assert.Equal(expected, actual);
        }
        finally
        {
            NativeMemory.Free(pointer);
        }
    }
}
