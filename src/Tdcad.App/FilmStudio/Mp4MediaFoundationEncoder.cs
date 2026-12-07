using System.IO;
using System.Runtime.InteropServices;
using Tdcad.Core.FilmStudio;

namespace Tdcad.App.FilmStudio;

/// <summary>
/// Zero-dependency native Windows Media Foundation MP4 encoder (H.264 video + AAC stereo audio).
/// Muxes BGRA32 rendered frames and synthesized 44.1 kHz 16-bit stereo PCM audio directly into
/// a standard H.264/AAC .mp4 file playable across Windows Media Player, VLC, and modern browsers.
/// </summary>
public sealed class Mp4MediaFoundationEncoder : IDisposable
{
    private const uint MF_VERSION = 0x00020070;
    private const uint MFSTARTUP_FULL = 0;

    // Media Foundation Attribute & Format GUIDs
    private static readonly Guid MF_MT_MAJOR_TYPE                = new("48EBA18E-F8C9-4687-BF11-0A74C9F96A8F");
    private static readonly Guid MF_MT_SUBTYPE                   = new("F7E34C9A-42E8-4714-B74B-CB29D72C35E5");
    private static readonly Guid MF_MT_AVG_BITRATE               = new("20332624-FB0D-4D9E-BD0D-CBF6786C102E");
    private static readonly Guid MF_MT_INTERLACE_MODE            = new("E2724BB8-E676-4806-B4B2-A8D6EFB44CCD");
    private static readonly Guid MF_MT_FRAME_SIZE                = new("1652C33D-D6B2-4012-B834-72030849A37D");
    private static readonly Guid MF_MT_FRAME_RATE                = new("C459A2E8-3D2C-4E44-B132-FEE5156C7BB0");
    private static readonly Guid MF_MT_PIXEL_ASPECT_RATIO        = new("C6376A1E-8D0A-4027-BE45-6D9A0AD39BB6");
    private static readonly Guid MF_MT_DEFAULT_STRIDE            = new("644B4E48-1E02-4516-B0EB-C01CA9D49AC6");
    private static readonly Guid MF_MT_MPEG2_PROFILE             = new("AD76A80B-2D5C-4E0B-B375-64E520137036");
    private static readonly Guid MF_READWRITE_ENABLE_HARDWARE_TRANSFORMS = new("A634A91C-822B-41B9-A494-4DE4643612B0");

    private static readonly Guid MF_MT_AUDIO_NUM_CHANNELS        = new("37E48BF5-645E-4C5B-89DE-ADA9E29B696A");
    private static readonly Guid MF_MT_AUDIO_SAMPLES_PER_SECOND  = new("5FAEEAE7-0290-4C31-9E8A-C534F68D9DBA");
    private static readonly Guid MF_MT_AUDIO_AVG_BYTES_PER_SECOND = new("1AAB75C8-CFEF-451C-AB95-AC034B8E1731");
    private static readonly Guid MF_MT_AUDIO_BLOCK_ALIGNMENT     = new("322DE230-9EEB-43BD-AB7A-FF412251541D");
    private static readonly Guid MF_MT_AUDIO_BITS_PER_SAMPLE     = new("F2DEB57F-40FA-4764-AA33-ED4F2D1FF669");

    private static readonly Guid MFMediaType_Video               = new("73646976-0000-0010-8000-00AA00389B71");
    private static readonly Guid MFMediaType_Audio               = new("73647561-0000-0010-8000-00AA00389B71");
    private static readonly Guid MFVideoFormat_H264              = new("34363248-0000-0010-8000-00AA00389B71");
    private static readonly Guid MFVideoFormat_RGB32             = new("00000016-0000-0010-8000-00AA00389B71");
    private static readonly Guid MFAudioFormat_AAC               = new("00001610-0000-0010-8000-00AA00389B71");
    private static readonly Guid MFAudioFormat_PCM               = new("00000001-0000-0010-8000-00AA00389B71");

    private readonly int _width;
    private readonly int _height;
    private readonly int _fps;
    private readonly long _frameDuration100Ns;
    private readonly bool _hasAudio;

    private IMFSinkWriter? _writer;
    private uint _videoStreamIndex;
    private uint _audioStreamIndex;
    private bool _mfStarted;
    private bool _finalized;
    private int _videoFramesWritten;
    private long _audioSamplesWritten;

    public Mp4MediaFoundationEncoder(
        string outputMp4Path,
        int width,
        int height,
        int fps,
        int videoBitrateBps = 10_000_000,
        bool includeAudio = true)
    {
        _width = width;
        _height = height;
        _fps = fps;
        _frameDuration100Ns = 10_000_000L / fps;
        _hasAudio = includeAudio;

        string? dir = Path.GetDirectoryName(outputMp4Path);
        if (!string.IsNullOrWhiteSpace(dir))
            Directory.CreateDirectory(dir);
        if (File.Exists(outputMp4Path))
            File.Delete(outputMp4Path);

        CheckHr(MFStartup(MF_VERSION, MFSTARTUP_FULL), "MFStartup");
        _mfStarted = true;

        try
        {
            CheckHr(MFCreateAttributes(out var sinkAttrs, 1), "MFCreateAttributes");
            CheckHr(sinkAttrs.SetUINT32(MF_READWRITE_ENABLE_HARDWARE_TRANSFORMS, 1), "EnableHardwareTransforms");
            CheckHr(MFCreateSinkWriterFromURL(outputMp4Path, IntPtr.Zero, sinkAttrs, out _writer), "MFCreateSinkWriterFromURL");
            Marshal.ReleaseComObject(sinkAttrs);

            // 1. Configure H.264 Output Video Stream
            CheckHr(MFCreateMediaType(out var videoOut), "MFCreateMediaType(videoOut)");
            CheckHr(videoOut.SetGUID(MF_MT_MAJOR_TYPE, MFMediaType_Video), "videoOut.MajorType");
            CheckHr(videoOut.SetGUID(MF_MT_SUBTYPE, MFVideoFormat_H264), "videoOut.Subtype");
            CheckHr(videoOut.SetUINT32(MF_MT_AVG_BITRATE, (uint)videoBitrateBps), "videoOut.Bitrate");
            CheckHr(videoOut.SetUINT32(MF_MT_INTERLACE_MODE, 2), "videoOut.Progressive"); // MFVideoInterlace_Progressive = 2
            CheckHr(videoOut.SetUINT64(MF_MT_FRAME_SIZE, PackUInt64((uint)width, (uint)height)), "videoOut.FrameSize");
            CheckHr(videoOut.SetUINT64(MF_MT_FRAME_RATE, PackUInt64((uint)fps, 1)), "videoOut.FrameRate");
            CheckHr(videoOut.SetUINT64(MF_MT_PIXEL_ASPECT_RATIO, PackUInt64(1, 1)), "videoOut.AspectRatio");
            CheckHr(videoOut.SetUINT32(MF_MT_MPEG2_PROFILE, 77), "videoOut.H264MainProfile"); // eAVEncH264VProfile_Main = 77
            CheckHr(_writer.AddStream(videoOut, out _videoStreamIndex), "AddStream(video)");
            Marshal.ReleaseComObject(videoOut);

            // 2. Configure RGB32 (Top-Down BGRA) Input Video Type
            CheckHr(MFCreateMediaType(out var videoIn), "MFCreateMediaType(videoIn)");
            CheckHr(videoIn.SetGUID(MF_MT_MAJOR_TYPE, MFMediaType_Video), "videoIn.MajorType");
            CheckHr(videoIn.SetGUID(MF_MT_SUBTYPE, MFVideoFormat_RGB32), "videoIn.Subtype");
            CheckHr(videoIn.SetUINT32(MF_MT_INTERLACE_MODE, 2), "videoIn.Progressive");
            CheckHr(videoIn.SetUINT64(MF_MT_FRAME_SIZE, PackUInt64((uint)width, (uint)height)), "videoIn.FrameSize");
            CheckHr(videoIn.SetUINT64(MF_MT_FRAME_RATE, PackUInt64((uint)fps, 1)), "videoIn.FrameRate");
            CheckHr(videoIn.SetUINT64(MF_MT_PIXEL_ASPECT_RATIO, PackUInt64(1, 1)), "videoIn.AspectRatio");
            CheckHr(videoIn.SetUINT32(MF_MT_DEFAULT_STRIDE, (uint)(width * 4)), "videoIn.Stride");
            CheckHr(_writer.SetInputMediaType(_videoStreamIndex, videoIn, null), "SetInputMediaType(video)");
            Marshal.ReleaseComObject(videoIn);

            // 3. Configure AAC Audio Output + 44.1 kHz 16-bit Stereo PCM Input
            if (_hasAudio)
            {
                CheckHr(MFCreateMediaType(out var audioOut), "MFCreateMediaType(audioOut)");
                CheckHr(audioOut.SetGUID(MF_MT_MAJOR_TYPE, MFMediaType_Audio), "audioOut.MajorType");
                CheckHr(audioOut.SetGUID(MF_MT_SUBTYPE, MFAudioFormat_AAC), "audioOut.Subtype");
                CheckHr(audioOut.SetUINT32(MF_MT_AUDIO_BITS_PER_SAMPLE, 16), "audioOut.Bits");
                CheckHr(audioOut.SetUINT32(MF_MT_AUDIO_SAMPLES_PER_SECOND, FilmAudioSynthesizer.SampleRate), "audioOut.Rate");
                CheckHr(audioOut.SetUINT32(MF_MT_AUDIO_NUM_CHANNELS, FilmAudioSynthesizer.Channels), "audioOut.Channels");
                CheckHr(audioOut.SetUINT32(MF_MT_AUDIO_AVG_BYTES_PER_SECOND, 24000), "audioOut.Bitrate"); // 192 kbps
                CheckHr(_writer.AddStream(audioOut, out _audioStreamIndex), "AddStream(audio)");
                Marshal.ReleaseComObject(audioOut);

                CheckHr(MFCreateMediaType(out var audioIn), "MFCreateMediaType(audioIn)");
                CheckHr(audioIn.SetGUID(MF_MT_MAJOR_TYPE, MFMediaType_Audio), "audioIn.MajorType");
                CheckHr(audioIn.SetGUID(MF_MT_SUBTYPE, MFAudioFormat_PCM), "audioIn.Subtype");
                CheckHr(audioIn.SetUINT32(MF_MT_AUDIO_BITS_PER_SAMPLE, 16), "audioIn.Bits");
                CheckHr(audioIn.SetUINT32(MF_MT_AUDIO_SAMPLES_PER_SECOND, FilmAudioSynthesizer.SampleRate), "audioIn.Rate");
                CheckHr(audioIn.SetUINT32(MF_MT_AUDIO_NUM_CHANNELS, FilmAudioSynthesizer.Channels), "audioIn.Channels");
                CheckHr(audioIn.SetUINT32(MF_MT_AUDIO_BLOCK_ALIGNMENT, 4), "audioIn.BlockAlign");
                CheckHr(audioIn.SetUINT32(MF_MT_AUDIO_AVG_BYTES_PER_SECOND, FilmAudioSynthesizer.SampleRate * 4), "audioIn.BytesPerSec");
                CheckHr(_writer.SetInputMediaType(_audioStreamIndex, audioIn, null), "SetInputMediaType(audio)");
                Marshal.ReleaseComObject(audioIn);
            }

            CheckHr(_writer.BeginWriting(), "BeginWriting");
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void WriteVideoFrame(byte[] topDownBgra)
    {
        if (_writer is null) throw new ObjectDisposedException(nameof(Mp4MediaFoundationEncoder));
        int expectedBytes = _width * _height * 4;
        if (topDownBgra.Length < expectedBytes)
            throw new ArgumentException($"Expected at least {expectedBytes} BGRA bytes, got {topDownBgra.Length}.");

        long timestamp = _videoFramesWritten * _frameDuration100Ns;
        CheckHr(MFCreateMemoryBuffer((uint)expectedBytes, out var buffer), "MFCreateMemoryBuffer(video)");
        try
        {
            CheckHr(buffer.Lock(out IntPtr dst, out _, out _), "buffer.Lock(video)");
            try
            {
                Marshal.Copy(topDownBgra, 0, dst, expectedBytes);
            }
            finally
            {
                CheckHr(buffer.Unlock(), "buffer.Unlock(video)");
            }
            CheckHr(buffer.SetCurrentLength((uint)expectedBytes), "buffer.SetCurrentLength(video)");

            CheckHr(MFCreateSample(out var sample), "MFCreateSample(video)");
            try
            {
                CheckHr(sample.AddBuffer(buffer), "sample.AddBuffer(video)");
                CheckHr(sample.SetSampleTime(timestamp), "sample.SetSampleTime(video)");
                CheckHr(sample.SetSampleDuration(_frameDuration100Ns), "sample.SetSampleDuration(video)");
                CheckHr(_writer.WriteSample(_videoStreamIndex, sample), "WriteSample(video)");
            }
            finally
            {
                Marshal.ReleaseComObject(sample);
            }
        }
        finally
        {
            Marshal.ReleaseComObject(buffer);
        }

        _videoFramesWritten++;
    }

    /// <summary>
    /// Writes a slice of interleaved 16-bit stereo PCM audio frames (each frame = 2 shorts = 4 bytes).
    /// </summary>
    public void WriteAudioChunk(short[] stereoPcm16, int startSampleFrame, int sampleFrameCount)
    {
        if (!_hasAudio || sampleFrameCount <= 0) return;
        if (_writer is null) throw new ObjectDisposedException(nameof(Mp4MediaFoundationEncoder));

        int byteCount = sampleFrameCount * 4;
        long timestamp = (_audioSamplesWritten * 10_000_000L) / FilmAudioSynthesizer.SampleRate;
        long duration = (sampleFrameCount * 10_000_000L) / FilmAudioSynthesizer.SampleRate;

        CheckHr(MFCreateMemoryBuffer((uint)byteCount, out var buffer), "MFCreateMemoryBuffer(audio)");
        try
        {
            CheckHr(buffer.Lock(out IntPtr dst, out _, out _), "buffer.Lock(audio)");
            try
            {
                Marshal.Copy(stereoPcm16, startSampleFrame * 2, dst, sampleFrameCount * 2);
            }
            finally
            {
                CheckHr(buffer.Unlock(), "buffer.Unlock(audio)");
            }
            CheckHr(buffer.SetCurrentLength((uint)byteCount), "buffer.SetCurrentLength(audio)");

            CheckHr(MFCreateSample(out var sample), "MFCreateSample(audio)");
            try
            {
                CheckHr(sample.AddBuffer(buffer), "sample.AddBuffer(audio)");
                CheckHr(sample.SetSampleTime(timestamp), "sample.SetSampleTime(audio)");
                CheckHr(sample.SetSampleDuration(duration), "sample.SetSampleDuration(audio)");
                CheckHr(_writer.WriteSample(_audioStreamIndex, sample), "WriteSample(audio)");
            }
            finally
            {
                Marshal.ReleaseComObject(sample);
            }
        }
        finally
        {
            Marshal.ReleaseComObject(buffer);
        }

        _audioSamplesWritten += sampleFrameCount;
    }

    public void Finish()
    {
        if (_finalized || _writer is null) return;
        _finalized = true;
        CheckHr(_writer.FinalizeWriter(), "IMFSinkWriter.Finalize");
    }

    public void Dispose()
    {
        if (_writer is not null)
        {
            if (!_finalized)
            {
                try { _writer.FinalizeWriter(); } catch { }
                _finalized = true;
            }
            Marshal.ReleaseComObject(_writer);
            _writer = null;
        }
        if (_mfStarted)
        {
            _mfStarted = false;
            MFShutdown();
        }
    }

    private static ulong PackUInt64(uint high, uint low) => ((ulong)high << 32) | low;

    private static void CheckHr(int hr, string context)
    {
        if (hr < 0)
            throw new COMException($"Media Foundation call '{context}' failed with HRESULT 0x{hr:X8}.", hr);
    }

    // =========================================================================
    // Native Windows Media Foundation P/Invoke & COM Interfaces
    // =========================================================================

    [DllImport("mfplat.dll", ExactSpelling = true)]
    private static extern int MFStartup(uint version, uint dwFlags);

    [DllImport("mfplat.dll", ExactSpelling = true)]
    private static extern int MFShutdown();

    [DllImport("mfplat.dll", ExactSpelling = true)]
    private static extern int MFCreateAttributes(out IMFAttributes ppMFAttributes, uint cInitialSize);

    [DllImport("mfplat.dll", ExactSpelling = true)]
    private static extern int MFCreateMediaType(out IMFMediaType ppMFType);

    [DllImport("mfplat.dll", ExactSpelling = true)]
    private static extern int MFCreateSample(out IMFSample ppIMFSample);

    [DllImport("mfplat.dll", ExactSpelling = true)]
    private static extern int MFCreateMemoryBuffer(uint cbMaxLength, out IMFMediaBuffer ppBuffer);

    [DllImport("mfreadwrite.dll", ExactSpelling = true)]
    private static extern int MFCreateSinkWriterFromURL(
        [MarshalAs(UnmanagedType.LPWStr)] string pwszOutputURL,
        IntPtr pByteStream,
        IMFAttributes? pAttributes,
        out IMFSinkWriter ppSinkWriter);

    [ComImport, Guid("2CD2D921-C447-44A7-A13C-4ADABFC247E3"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMFAttributes
    {
        [PreserveSig] int GetItem(in Guid guidKey, IntPtr pValue);
        [PreserveSig] int GetItemType(in Guid guidKey, out int pType);
        [PreserveSig] int CompareItem(in Guid guidKey, IntPtr value, out bool pbResult);
        [PreserveSig] int Compare(IMFAttributes pTheirs, int matchType, out bool pbResult);
        [PreserveSig] int GetUINT32(in Guid guidKey, out uint punValue);
        [PreserveSig] int GetUINT64(in Guid guidKey, out ulong punValue);
        [PreserveSig] int GetDouble(in Guid guidKey, out double pfValue);
        [PreserveSig] int GetGUID(in Guid guidKey, out Guid pguidValue);
        [PreserveSig] int GetStringLength(in Guid guidKey, out uint pcchLength);
        [PreserveSig] int GetString(in Guid guidKey, IntPtr pwszValue, uint cchBufSize, out uint pcchLength);
        [PreserveSig] int GetAllocatedString(in Guid guidKey, out IntPtr ppwszValue, out uint pcchLength);
        [PreserveSig] int GetBlobSize(in Guid guidKey, out uint pcbBlobSize);
        [PreserveSig] int GetBlob(in Guid guidKey, [Out] byte[] pBuf, uint cbBufSize, out uint pcbBlobSize);
        [PreserveSig] int GetAllocatedBlob(in Guid guidKey, out IntPtr ppBuf, out uint pcbSize);
        [PreserveSig] int GetUnknown(in Guid guidKey, in Guid riid, out IntPtr ppv);
        [PreserveSig] int SetItem(in Guid guidKey, IntPtr value);
        [PreserveSig] int DeleteItem(in Guid guidKey);
        [PreserveSig] int DeleteAllItems();
        [PreserveSig] int SetUINT32(in Guid guidKey, uint unValue);
        [PreserveSig] int SetUINT64(in Guid guidKey, ulong unValue);
        [PreserveSig] int SetDouble(in Guid guidKey, double fValue);
        [PreserveSig] int SetGUID(in Guid guidKey, in Guid guidValue);
        [PreserveSig] int SetString(in Guid guidKey, [MarshalAs(UnmanagedType.LPWStr)] string wszValue);
        [PreserveSig] int SetBlob(in Guid guidKey, byte[] pBuf, uint cbBufSize);
        [PreserveSig] int SetUnknown(in Guid guidKey, [MarshalAs(UnmanagedType.IUnknown)] object pUnknown);
        [PreserveSig] int LockStore();
        [PreserveSig] int UnlockStore();
        [PreserveSig] int GetCount(out uint pcItems);
        [PreserveSig] int GetItemByIndex(uint unIndex, out Guid pguidKey, IntPtr pValue);
        [PreserveSig] int CopyAllItems(IMFAttributes pDest);
    }

    [ComImport, Guid("44AE0FA8-EA31-4109-8D2E-4CAE4997C555"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMFMediaType
    {
        // Inherited IMFAttributes vtable (30 slots)
        [PreserveSig] int GetItem(in Guid guidKey, IntPtr pValue);
        [PreserveSig] int GetItemType(in Guid guidKey, out int pType);
        [PreserveSig] int CompareItem(in Guid guidKey, IntPtr value, out bool pbResult);
        [PreserveSig] int Compare(IMFAttributes pTheirs, int matchType, out bool pbResult);
        [PreserveSig] int GetUINT32(in Guid guidKey, out uint punValue);
        [PreserveSig] int GetUINT64(in Guid guidKey, out ulong punValue);
        [PreserveSig] int GetDouble(in Guid guidKey, out double pfValue);
        [PreserveSig] int GetGUID(in Guid guidKey, out Guid pguidValue);
        [PreserveSig] int GetStringLength(in Guid guidKey, out uint pcchLength);
        [PreserveSig] int GetString(in Guid guidKey, IntPtr pwszValue, uint cchBufSize, out uint pcchLength);
        [PreserveSig] int GetAllocatedString(in Guid guidKey, out IntPtr ppwszValue, out uint pcchLength);
        [PreserveSig] int GetBlobSize(in Guid guidKey, out uint pcbBlobSize);
        [PreserveSig] int GetBlob(in Guid guidKey, [Out] byte[] pBuf, uint cbBufSize, out uint pcbBlobSize);
        [PreserveSig] int GetAllocatedBlob(in Guid guidKey, out IntPtr ppBuf, out uint pcbSize);
        [PreserveSig] int GetUnknown(in Guid guidKey, in Guid riid, out IntPtr ppv);
        [PreserveSig] int SetItem(in Guid guidKey, IntPtr value);
        [PreserveSig] int DeleteItem(in Guid guidKey);
        [PreserveSig] int DeleteAllItems();
        [PreserveSig] int SetUINT32(in Guid guidKey, uint unValue);
        [PreserveSig] int SetUINT64(in Guid guidKey, ulong unValue);
        [PreserveSig] int SetDouble(in Guid guidKey, double fValue);
        [PreserveSig] int SetGUID(in Guid guidKey, in Guid guidValue);
        [PreserveSig] int SetString(in Guid guidKey, [MarshalAs(UnmanagedType.LPWStr)] string wszValue);
        [PreserveSig] int SetBlob(in Guid guidKey, byte[] pBuf, uint cbBufSize);
        [PreserveSig] int SetUnknown(in Guid guidKey, [MarshalAs(UnmanagedType.IUnknown)] object pUnknown);
        [PreserveSig] int LockStore();
        [PreserveSig] int UnlockStore();
        [PreserveSig] int GetCount(out uint pcItems);
        [PreserveSig] int GetItemByIndex(uint unIndex, out Guid pguidKey, IntPtr pValue);
        [PreserveSig] int CopyAllItems(IMFAttributes pDest);

        // IMFMediaType methods
        [PreserveSig] int GetMajorType(out Guid pguidMajorType);
        [PreserveSig] int IsCompressedFormat(out bool pfCompressed);
        [PreserveSig] int IsEqual(IMFMediaType pIMediaType, out uint pdwFlags);
        [PreserveSig] int GetRepresentation(Guid guidRepresentation, out IntPtr ppvRepresentation);
        [PreserveSig] int FreeRepresentation(Guid guidRepresentation, IntPtr pvRepresentation);
    }

    [ComImport, Guid("045FA593-8799-42B8-BC8D-8968C6453507"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMFMediaBuffer
    {
        [PreserveSig] int Lock(out IntPtr ppbBuffer, out uint pcbMaxLength, out uint pcbCurrentLength);
        [PreserveSig] int Unlock();
        [PreserveSig] int GetCurrentLength(out uint pcbCurrentLength);
        [PreserveSig] int SetCurrentLength(uint cbCurrentLength);
        [PreserveSig] int GetMaxLength(out uint pcbMaxLength);
    }

    [ComImport, Guid("C40A00F2-B93A-4D80-AE8C-5A1C634F58E4"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMFSample
    {
        // Inherited IMFAttributes vtable (30 slots)
        [PreserveSig] int GetItem(in Guid guidKey, IntPtr pValue);
        [PreserveSig] int GetItemType(in Guid guidKey, out int pType);
        [PreserveSig] int CompareItem(in Guid guidKey, IntPtr value, out bool pbResult);
        [PreserveSig] int Compare(IMFAttributes pTheirs, int matchType, out bool pbResult);
        [PreserveSig] int GetUINT32(in Guid guidKey, out uint punValue);
        [PreserveSig] int GetUINT64(in Guid guidKey, out ulong punValue);
        [PreserveSig] int GetDouble(in Guid guidKey, out double pfValue);
        [PreserveSig] int GetGUID(in Guid guidKey, out Guid pguidValue);
        [PreserveSig] int GetStringLength(in Guid guidKey, out uint pcchLength);
        [PreserveSig] int GetString(in Guid guidKey, IntPtr pwszValue, uint cchBufSize, out uint pcchLength);
        [PreserveSig] int GetAllocatedString(in Guid guidKey, out IntPtr ppwszValue, out uint pcchLength);
        [PreserveSig] int GetBlobSize(in Guid guidKey, out uint pcbBlobSize);
        [PreserveSig] int GetBlob(in Guid guidKey, [Out] byte[] pBuf, uint cbBufSize, out uint pcbBlobSize);
        [PreserveSig] int GetAllocatedBlob(in Guid guidKey, out IntPtr ppBuf, out uint pcbSize);
        [PreserveSig] int GetUnknown(in Guid guidKey, in Guid riid, out IntPtr ppv);
        [PreserveSig] int SetItem(in Guid guidKey, IntPtr value);
        [PreserveSig] int DeleteItem(in Guid guidKey);
        [PreserveSig] int DeleteAllItems();
        [PreserveSig] int SetUINT32(in Guid guidKey, uint unValue);
        [PreserveSig] int SetUINT64(in Guid guidKey, ulong unValue);
        [PreserveSig] int SetDouble(in Guid guidKey, double fValue);
        [PreserveSig] int SetGUID(in Guid guidKey, in Guid guidValue);
        [PreserveSig] int SetString(in Guid guidKey, [MarshalAs(UnmanagedType.LPWStr)] string wszValue);
        [PreserveSig] int SetBlob(in Guid guidKey, byte[] pBuf, uint cbBufSize);
        [PreserveSig] int SetUnknown(in Guid guidKey, [MarshalAs(UnmanagedType.IUnknown)] object pUnknown);
        [PreserveSig] int LockStore();
        [PreserveSig] int UnlockStore();
        [PreserveSig] int GetCount(out uint pcItems);
        [PreserveSig] int GetItemByIndex(uint unIndex, out Guid pguidKey, IntPtr pValue);
        [PreserveSig] int CopyAllItems(IMFAttributes pDest);

        // IMFSample methods
        [PreserveSig] int GetSampleFlags(out uint pdwSampleFlags);
        [PreserveSig] int SetSampleFlags(uint dwSampleFlags);
        [PreserveSig] int GetSampleTime(out long phnsSampleTime);
        [PreserveSig] int SetSampleTime(long hnsSampleTime);
        [PreserveSig] int GetSampleDuration(out long phnsSampleDuration);
        [PreserveSig] int SetSampleDuration(long hnsSampleDuration);
        [PreserveSig] int GetBufferCount(out uint pdwBufferCount);
        [PreserveSig] int GetBufferByIndex(uint dwIndex, out IMFMediaBuffer ppBuffer);
        [PreserveSig] int ConvertToContiguousBuffer(out IMFMediaBuffer ppBuffer);
        [PreserveSig] int AddBuffer(IMFMediaBuffer pBuffer);
        [PreserveSig] int RemoveBufferByIndex(uint dwIndex);
        [PreserveSig] int RemoveAllBuffers();
        [PreserveSig] int GetTotalLength(out uint pcbTotalLength);
        [PreserveSig] int CopyToBuffer(IMFMediaBuffer pBuffer);
    }

    [ComImport, Guid("3137F1CD-FE5E-4805-A5D8-FB477448CB3D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMFSinkWriter
    {
        [PreserveSig] int AddStream(IMFMediaType pTargetMediaType, out uint pdwStreamIndex);
        [PreserveSig] int SetInputMediaType(uint dwStreamIndex, IMFMediaType pInputMediaType, IMFAttributes? pEncodingParameters);
        [PreserveSig] int BeginWriting();
        [PreserveSig] int WriteSample(uint dwStreamIndex, IMFSample pSample);
        [PreserveSig] int SendStreamTick(uint dwStreamIndex, long llTimestamp);
        [PreserveSig] int PlaceMarker(uint dwStreamIndex, IntPtr pvContext);
        [PreserveSig] int NotifyEndOfSegment(uint dwStreamIndex);
        [PreserveSig] int Flush(uint dwStreamIndex);
        [PreserveSig] int FinalizeWriter();
        [PreserveSig] int GetServiceForStream(uint dwStreamIndex, in Guid guidService, in Guid riid, out IntPtr ppvObject);
        [PreserveSig] int GetStatistics(uint dwStreamIndex, IntPtr pStats);
    }
}
