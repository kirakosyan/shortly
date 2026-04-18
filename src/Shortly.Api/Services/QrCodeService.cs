using QRCoder;

namespace Shortly.Api.Services;

public sealed class QrCodeService
{
    public byte[] GeneratePng(string content)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(content, QRCodeGenerator.ECCLevel.Q);

        var qrCode = new PngByteQRCode(data);
        return qrCode.GetGraphic(20);
    }
}
