using System;
using System.Runtime.InteropServices;
using System.Text;

namespace MaterialWasm;

/// <summary>
/// Writes C# strings as UTF-8 for the ahead-of-time DOM backend. Short strings
/// stay on the stack and copy once into a native buffer sized to their bytes.
/// </summary>
internal static unsafe class AotUtf8
{
    // Most writes to the page are short, so the bytes are made on the stack and
    // copied once into the native buffer: a write makes no managed byte[] of
    // its own. A long string takes the byte[] path, which is rare.
    private const int ShortText = 64;

    public static byte* Encode(string? value)
    {
        var text = value ?? string.Empty;

        if (text.Length <= ShortText)
        {
            // Three bytes is the most one char can take, so the stack buffer
            // always holds the whole string.
            Span<byte> stack = stackalloc byte[text.Length * 3];
            var count = WriteUtf8(text, stack);
            var native = (byte*)NativeMemory.Alloc((nuint)count + 1);
            for (var i = 0; i < count; i++) native[i] = stack[i];
            native[count] = 0;
            return native;
        }

        var bytes = Encoding.UTF8.GetBytes(text);
        var buffer = (byte*)NativeMemory.Alloc((nuint)bytes.Length + 1);
        for (var i = 0; i < bytes.Length; i++) buffer[i] = bytes[i];
        buffer[bytes.Length] = 0;
        return buffer;
    }

    // Writes the UTF-8 bytes of a string into a buffer and returns how many it
    // wrote, walking the chars itself as the AOT backend reads them. A pair of
    // surrogates is written as one four-byte character, and a lone surrogate
    // becomes the replacement character, the way UTF-8 reads them.
    private static int WriteUtf8(string text, Span<byte> buffer)
    {
        var index = 0;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c < 0x80)
            {
                buffer[index++] = (byte)c;
            }
            else if (c < 0x800)
            {
                buffer[index++] = (byte)(0xC0 | (c >> 6));
                buffer[index++] = (byte)(0x80 | (c & 0x3F));
            }
            else if (char.IsHighSurrogate(c) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
            {
                var point = 0x10000 + ((c - 0xD800) << 10) + (text[i + 1] - 0xDC00);
                buffer[index++] = (byte)(0xF0 | (point >> 18));
                buffer[index++] = (byte)(0x80 | ((point >> 12) & 0x3F));
                buffer[index++] = (byte)(0x80 | ((point >> 6) & 0x3F));
                buffer[index++] = (byte)(0x80 | (point & 0x3F));
                i++;
            }
            else if (char.IsSurrogate(c))
            {
                buffer[index++] = 0xEF;
                buffer[index++] = 0xBF;
                buffer[index++] = 0xBD;
            }
            else
            {
                buffer[index++] = (byte)(0xE0 | (c >> 12));
                buffer[index++] = (byte)(0x80 | ((c >> 6) & 0x3F));
                buffer[index++] = (byte)(0x80 | (c & 0x3F));
            }
        }
        return index;
    }
}
