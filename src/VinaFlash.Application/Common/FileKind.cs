namespace VinaFlash.Application.Common;

/// <summary>Xem mấy byte đầu để biết tệp có đúng là loại nó khai không. Đuôi tệp và Content-Type do người gửi tự ghi nên không tin được.</summary>
public static class FileKind
{
    public static bool Matches(string contentType, ReadOnlySpan<byte> head) => contentType.Trim().ToLowerInvariant() switch
    {
        "image/png" => head.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]),
        "image/jpeg" => head.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]),
        "image/webp" => head.StartsWith("RIFF"u8) && At(head, 8, "WEBP"u8),
        "audio/wav" => head.StartsWith("RIFF"u8) && At(head, 8, "WAVE"u8),
        "audio/ogg" => head.StartsWith("OggS"u8),
        "audio/webm" => head.StartsWith((ReadOnlySpan<byte>)[0x1A, 0x45, 0xDF, 0xA3]),
        "audio/mp4" => At(head, 4, "ftyp"u8),
        // Có nhãn ID3 ở đầu, hoặc vào thẳng khung MPEG (11 bit 1)
        "audio/mpeg" => head.StartsWith("ID3"u8) || (head.Length > 1 && head[0] == 0xFF && (head[1] & 0xE0) == 0xE0),
        _ => false
    };

    private static bool At(ReadOnlySpan<byte> head, int from, ReadOnlySpan<byte> mark) => head.Length >= from + mark.Length && head.Slice(from, mark.Length).SequenceEqual(mark);
}
