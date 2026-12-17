using Avalonia.Media.Imaging;

namespace RomVaultAv.Helper;

public sealed class AssetBitmapExtension
{
    private readonly string _fileName;

    public AssetBitmapExtension(string fileName)
    {
        _fileName = fileName;
    }

    public Bitmap? ProvideValue() => AssetsHelper.GetBitmap(_fileName);
}
