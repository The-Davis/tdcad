using System.Buffers.Binary;

namespace Tdcad.Core.Interop.SourceEngine;

/// <summary>
/// Pure-C# LZMA1 solo-stream decoder used to read Steam Workshop legacy <c>_legacy.bin</c> addons
/// without external NuGet dependencies.
/// </summary>
public static class LzmaDecoder
{
    private const int NumStates = 12;
    private const int NumPosSlotBits = 6;
    private const int NumLenToPosStates = 4;
    private const int NumAlignBits = 4;
    private const int StartPosModelIndex = 4;
    private const int EndPosModelIndex = 14;
    private const int NumFullDistances = 1 << (EndPosModelIndex / 2);
    private const int NumPosStatesMax = 1 << 4;
    private const int MatchMinLen = 2;
    private const int BitModelTotal = 1 << 11;
    private const int NumMoveBits = 5;

    public static byte[] Decompress(ReadOnlySpan<byte> compressed) =>
        DecompressInternal(compressed, int.MaxValue);

    public static byte[] DecompressPrefix(ReadOnlySpan<byte> compressed, int maxOutputBytes) =>
        DecompressInternal(compressed, maxOutputBytes);

    private static byte[] DecompressInternal(ReadOnlySpan<byte> src, int maxOutputBytes)
    {
        if (src.Length < 18)
            throw new InvalidDataException("LZMA stream is too short.");

        byte props = src[0];
        if (props >= 9 * 5 * 5)
            throw new InvalidDataException($"Invalid LZMA properties byte: {props}.");

        int lc = props % 9;
        int rem = props / 9;
        int lp = rem % 5;
        int pb = rem / 5;

        uint dictSize = BinaryPrimitives.ReadUInt32LittleEndian(src.Slice(1, 4));
        if (dictSize < 4096) dictSize = 4096;

        long outSizeRaw = BinaryPrimitives.ReadInt64LittleEndian(src.Slice(5, 8));
        bool hasKnownSize = outSizeRaw >= 0;
        long targetLimit = hasKnownSize ? System.Math.Min(outSizeRaw, maxOutputBytes) : maxOutputBytes;

        if (hasKnownSize && outSizeRaw == 0)
            return [];

        int initCap = hasKnownSize
            ? (int)System.Math.Min(outSizeRaw, System.Math.Min(maxOutputBytes, 16 * 1024 * 1024))
            : System.Math.Min(maxOutputBytes, 256 * 1024);

        var output = new List<byte>(System.Math.Max(256, initCap));
        int srcPos = 13;
        var rc = new RangeDecoder(src, ref srcPos);

        int numPosStates = 1 << pb;
        int posStateMask = numPosStates - 1;
        int literalPosMask = (1 << lp) - 1;

        var isMatch = new ushort[NumStates << 4];
        var isRep = new ushort[NumStates];
        var isRepG0 = new ushort[NumStates];
        var isRepG1 = new ushort[NumStates];
        var isRepG2 = new ushort[NumStates];
        var isRep0Long = new ushort[NumStates << 4];
        InitProbs(isMatch);
        InitProbs(isRep);
        InitProbs(isRepG0);
        InitProbs(isRepG1);
        InitProbs(isRepG2);
        InitProbs(isRep0Long);

        var posSlotDecoders = new ushort[NumLenToPosStates][];
        for (int i = 0; i < NumLenToPosStates; i++)
        {
            posSlotDecoders[i] = new ushort[1 << NumPosSlotBits];
            InitProbs(posSlotDecoders[i]);
        }

        var posDecoders = new ushort[NumFullDistances - EndPosModelIndex];
        InitProbs(posDecoders);

        var posAlignDecoder = new ushort[1 << NumAlignBits];
        InitProbs(posAlignDecoder);

        int numLitStates = 1 << (lc + lp);
        var litProbs = new ushort[numLitStates * 0x300];
        InitProbs(litProbs);

        var lenDecoder = new LenDecoder(numPosStates);
        var repLenDecoder = new LenDecoder(numPosStates);

        int state = 0;
        uint rep0 = 0, rep1 = 0, rep2 = 0, rep3 = 0;

        while (output.Count < targetLimit)
        {
            int posState = output.Count & posStateMask;
            if (rc.DecodeBit(src, ref srcPos, ref isMatch[(state << 4) + posState]) == 0)
            {
                byte prevByte = output.Count > 0 ? output[^1] : (byte)0;
                int litState = ((output.Count & literalPosMask) << lc) + (prevByte >> (8 - lc));
                int litOffset = litState * 0x300;
                bool matched = state >= 7;
                byte matchByte = matched && (int)(rep0 + 1) <= output.Count ? output[output.Count - (int)rep0 - 1] : (byte)0;
                byte b = DecodeLiteral(ref rc, src, ref srcPos, litProbs, litOffset, matched, matchByte);
                output.Add(b);
                state = UpdateCharState(state);
            }
            else
            {
                int len;
                if (rc.DecodeBit(src, ref srcPos, ref isRep[state]) == 1)
                {
                    len = 0;
                    if (rc.DecodeBit(src, ref srcPos, ref isRepG0[state]) == 0)
                    {
                        if (rc.DecodeBit(src, ref srcPos, ref isRep0Long[(state << 4) + posState]) == 0)
                        {
                            state = state < 7 ? 9 : 11;
                            byte b = output.Count > (int)rep0 ? output[output.Count - (int)rep0 - 1] : (byte)0;
                            output.Add(b);
                            continue;
                        }
                    }
                    else
                    {
                        uint dist;
                        if (rc.DecodeBit(src, ref srcPos, ref isRepG1[state]) == 0)
                        {
                            dist = rep1;
                        }
                        else
                        {
                            if (rc.DecodeBit(src, ref srcPos, ref isRepG2[state]) == 0)
                                dist = rep2;
                            else
                            {
                                dist = rep3;
                                rep3 = rep2;
                            }
                            rep2 = rep1;
                        }
                        rep1 = rep0;
                        rep0 = dist;
                    }
                    len = repLenDecoder.Decode(ref rc, src, ref srcPos, posState) + MatchMinLen;
                    state = state < 7 ? 8 : 11;
                }
                else
                {
                    rep3 = rep2;
                    rep2 = rep1;
                    rep1 = rep0;
                    len = MatchMinLen + lenDecoder.Decode(ref rc, src, ref srcPos, posState);
                    state = state < 7 ? 7 : 10;

                    int lenToPos = len - MatchMinLen;
                    if (lenToPos >= NumLenToPosStates) lenToPos = NumLenToPosStates - 1;
                    int posSlot = DecodeBitTree(ref rc, src, ref srcPos, posSlotDecoders[lenToPos], 0, NumPosSlotBits);
                    if (posSlot >= StartPosModelIndex)
                    {
                        int numDirectBits = (posSlot >> 1) - 1;
                        uint d = (uint)((2 | (posSlot & 1)) << numDirectBits);
                        if (posSlot < EndPosModelIndex)
                        {
                            d += (uint)DecodeReverseBitTree(ref rc, src, ref srcPos, posDecoders, (int)d - posSlot - 1, numDirectBits);
                        }
                        else
                        {
                            d += rc.DecodeDirectBits(src, ref srcPos, numDirectBits - NumAlignBits) << NumAlignBits;
                            d += (uint)DecodeReverseBitTree(ref rc, src, ref srcPos, posAlignDecoder, 0, NumAlignBits);
                        }
                        rep0 = d;
                    }
                    else
                    {
                        rep0 = (uint)posSlot;
                    }

                    if (rep0 == 0xFFFFFFFFu)
                        break; // EOS marker
                }

                int copyLen = (int)System.Math.Min(len, targetLimit - output.Count);
                int srcBack = output.Count - (int)rep0 - 1;
                if (srcBack < 0)
                    throw new InvalidDataException("Corrupt LZMA back-reference beyond start of output.");
                for (int k = 0; k < copyLen; k++)
                    output.Add(output[srcBack + k]);
            }
        }

        return [.. output];
    }

    private static byte DecodeLiteral(
        ref RangeDecoder rc,
        ReadOnlySpan<byte> src,
        ref int srcPos,
        ushort[] probs,
        int offset,
        bool matched,
        byte matchByte)
    {
        int symbol = 1;
        if (matched)
        {
            do
            {
                int matchBit = (matchByte >> 7) & 1;
                matchByte <<= 1;
                int bit = rc.DecodeBit(src, ref srcPos, ref probs[offset + ((1 + matchBit) << 8) + symbol]);
                symbol = (symbol << 1) | bit;
                if (matchBit != bit) break;
            }
            while (symbol < 0x100);
        }
        while (symbol < 0x100)
            symbol = (symbol << 1) | rc.DecodeBit(src, ref srcPos, ref probs[offset + symbol]);

        return (byte)(symbol - 0x100);
    }

    private static int DecodeBitTree(ref RangeDecoder rc, ReadOnlySpan<byte> src, ref int srcPos, ushort[] probs, int offset, int numBits)
    {
        int m = 1;
        for (int i = 0; i < numBits; i++)
            m = (m << 1) | rc.DecodeBit(src, ref srcPos, ref probs[offset + m]);
        return m - (1 << numBits);
    }

    private static int DecodeReverseBitTree(ref RangeDecoder rc, ReadOnlySpan<byte> src, ref int srcPos, ushort[] probs, int offset, int numBits)
    {
        int m = 1;
        int symbol = 0;
        for (int i = 0; i < numBits; i++)
        {
            int bit = rc.DecodeBit(src, ref srcPos, ref probs[offset + m]);
            m = (m << 1) | bit;
            symbol |= bit << i;
        }
        return symbol;
    }

    private static int UpdateCharState(int s) =>
        s < 4 ? 0 : (s < 10 ? s - 3 : s - 6);

    private static void InitProbs(ushort[] probs) =>
        Array.Fill(probs, (ushort)(BitModelTotal >> 1));

    private struct RangeDecoder
    {
        public uint Range;
        public uint Code;

        public RangeDecoder(ReadOnlySpan<byte> src, ref int pos)
        {
            Range = 0xFFFFFFFFu;
            Code = 0;
            for (int i = 0; i < 5; i++)
                Code = (Code << 8) | (pos < src.Length ? src[pos++] : (byte)0);
        }

        public int DecodeBit(ReadOnlySpan<byte> src, ref int pos, ref ushort prob)
        {
            uint bound = (Range >> 11) * prob;
            if (Code < bound)
            {
                Range = bound;
                prob += (ushort)((BitModelTotal - prob) >> NumMoveBits);
                if (Range < 0x01000000u)
                {
                    Range <<= 8;
                    Code = (Code << 8) | (pos < src.Length ? src[pos++] : (byte)0);
                }
                return 0;
            }
            else
            {
                Range -= bound;
                Code -= bound;
                prob -= (ushort)(prob >> NumMoveBits);
                if (Range < 0x01000000u)
                {
                    Range <<= 8;
                    Code = (Code << 8) | (pos < src.Length ? src[pos++] : (byte)0);
                }
                return 1;
            }
        }

        public uint DecodeDirectBits(ReadOnlySpan<byte> src, ref int pos, int numBits)
        {
            uint result = 0;
            for (int i = numBits; i > 0; i--)
            {
                Range >>= 1;
                uint t = (Code - Range) >> 31;
                Code -= Range & (t - 1);
                result = (result << 1) | (1u - t);
                if (Range < 0x01000000u)
                {
                    Range <<= 8;
                    Code = (Code << 8) | (pos < src.Length ? src[pos++] : (byte)0);
                }
            }
            return result;
        }
    }

    private sealed class LenDecoder
    {
        private ushort _choice;
        private ushort _choice2;
        private readonly ushort[][] _lowCoder;
        private readonly ushort[][] _midCoder;
        private readonly ushort[] _highCoder = new ushort[1 << 8];

        public LenDecoder(int numPosStates)
        {
            _choice = BitModelTotal >> 1;
            _choice2 = BitModelTotal >> 1;
            _lowCoder = new ushort[numPosStates][];
            _midCoder = new ushort[numPosStates][];
            for (int i = 0; i < numPosStates; i++)
            {
                _lowCoder[i] = new ushort[8];
                _midCoder[i] = new ushort[8];
                InitProbs(_lowCoder[i]);
                InitProbs(_midCoder[i]);
            }
            InitProbs(_highCoder);
        }

        public int Decode(ref RangeDecoder rc, ReadOnlySpan<byte> src, ref int pos, int posState)
        {
            if (rc.DecodeBit(src, ref pos, ref _choice) == 0)
                return DecodeBitTree(ref rc, src, ref pos, _lowCoder[posState], 0, 3);
            if (rc.DecodeBit(src, ref pos, ref _choice2) == 0)
                return 8 + DecodeBitTree(ref rc, src, ref pos, _midCoder[posState], 0, 3);
            return 16 + DecodeBitTree(ref rc, src, ref pos, _highCoder, 0, 8);
        }
    }
}
