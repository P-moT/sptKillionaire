// Killionaire - Copyright (C) 2026 P_moT
// SPDX-License-Identifier: GPL-3.0-only

using System;
using System.IO;

namespace Killionaire;

// Reads .wav files itself, because Unity's own sound file loader isn't in the IL2CPP game: Tarkov never uses it, so the
// build left it out
internal sealed class WavFile
{
    private const int Pcm = 1;
    private const int Float = 3;
    private const int Extensible = 0xFFFE; // The real format is the start of a GUID later in the header

    internal int Channels { get; private set; }
    internal int Frequency { get; private set; }
    internal float[] Samples { get; private set; } // Interleaved, -1 to 1

    internal static WavFile Read(byte[] data)
    {
        ReadOnlySpan<byte> file = data;
        if (file.Length < 12 || !file[..4].SequenceEqual("RIFF"u8) || !file.Slice(8, 4).SequenceEqual("WAVE"u8))
        {
            throw new InvalidDataException("not a WAV file");
        }

        ReadOnlySpan<byte> header = default;
        long at = 12;
        while (at + 8 <= file.Length)
        {
            ReadOnlySpan<byte> id = file.Slice((int)at, 4);
            long size = BitConverter.ToUInt32(file.Slice((int)at + 4, 4));
            ReadOnlySpan<byte> chunk = file.Slice((int)at + 8, (int)Math.Min(size, file.Length - at - 8)); // Some writers leave the size unset
            if (id.SequenceEqual("fmt "u8))
            {
                header = chunk;
            }
            else if (id.SequenceEqual("data"u8))
            {
                return Decode(header, chunk);
            }
            at += 8 + size + (size & 1); // Chunks are padded to an even length
        }
        throw new InvalidDataException("no sound data in it");
    }

    private static WavFile Decode(ReadOnlySpan<byte> header, ReadOnlySpan<byte> data)
    {
        if (header.Length < 16)
        {
            throw new InvalidDataException("no format in it");
        }
        int format = BitConverter.ToUInt16(header);
        int channels = BitConverter.ToUInt16(header[2..]);
        int frequency = BitConverter.ToInt32(header[4..]);
        int bits = BitConverter.ToUInt16(header[14..]);
        if (format == Extensible && header.Length >= 26)
        {
            format = BitConverter.ToUInt16(header[24..]);
        }
        bool supported = (format == Pcm && (bits is 8 or 16 or 24 or 32)) || (format == Float && bits == 32);
        if (!supported || channels == 0 || frequency <= 0)
        {
            throw new InvalidDataException($"format {format} at {bits} bits isn't supported, save it as 16-bit PCM");
        }

        int bytes = bits / 8;
        var samples = new float[data.Length / (bytes * channels) * channels];
        if (samples.Length == 0)
        {
            throw new InvalidDataException("it's empty");
        }
        for (int i = 0; i < samples.Length; i++)
        {
            ReadOnlySpan<byte> sample = data.Slice(i * bytes, bytes);
            samples[i] = bits switch
            {
                8 => (sample[0] - 128) / 128f, // The only unsigned one
                16 => BitConverter.ToInt16(sample) / 32768f,
                24 => (sample[0] << 8 | sample[1] << 16 | sample[2] << 24) / 2147483648f,
                _ => format == Float ? BitConverter.ToSingle(sample) : BitConverter.ToInt32(sample) / 2147483648f,
            };
        }
        return new WavFile { Channels = channels, Frequency = frequency, Samples = samples };
    }
}
