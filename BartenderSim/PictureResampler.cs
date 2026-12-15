using System.Numerics;

namespace BartenderSim;

public static class PictureResampler
{
    private const int BytesPerPixel = 4;
    private const int Subsamples = 4;

    public static byte[] CropSquare(byte[] pixels, int width, int height, int pitch, Vector2 cropMin, float cropSize, int outputSize)
    {
        var output = new byte[outputSize * outputSize * BytesPerPixel];
        var step = cropSize / outputSize;
        const float sampleCount = Subsamples * Subsamples;
        for (var outputY = 0; outputY < outputSize; outputY++)
        {
            for (var outputX = 0; outputX < outputSize; outputX++)
            {
                var blue = 0f;
                var green = 0f;
                var red = 0f;
                var alpha = 0f;
                for (var subY = 0; subY < Subsamples; subY++)
                {
                    for (var subX = 0; subX < Subsamples; subX++)
                    {
                        var sourceX = cropMin.X + ((outputX + ((subX + 0.5f) / Subsamples)) * step) - 0.5f;
                        var sourceY = cropMin.Y + ((outputY + ((subY + 0.5f) / Subsamples)) * step) - 0.5f;
                        var sample = Bilinear(pixels, width, height, pitch, sourceX, sourceY);
                        blue += sample.X * sample.W;
                        green += sample.Y * sample.W;
                        red += sample.Z * sample.W;
                        alpha += sample.W;
                    }
                }

                var offset = ((outputY * outputSize) + outputX) * BytesPerPixel;
                if (alpha > 0f)
                {
                    output[offset] = ToByte(blue / alpha);
                    output[offset + 1] = ToByte(green / alpha);
                    output[offset + 2] = ToByte(red / alpha);
                }

                output[offset + 3] = ToByte(alpha / sampleCount * 255f);
            }
        }

        return output;
    }

    public static void PlaceOver(byte[] foreground, byte[] background)
    {
        for (var offset = 0; offset + 3 < foreground.Length; offset += BytesPerPixel)
        {
            var coverage = foreground[offset + 3] / 255f;
            for (var channel = 0; channel < 3; channel++)
            {
                foreground[offset + channel] = ToByte((foreground[offset + channel] * coverage) + (background[offset + channel] * (1f - coverage)));
            }

            foreground[offset + 3] = 255;
        }
    }

    private static Vector4 Bilinear(byte[] pixels, int width, int height, int pitch, float x, float y)
    {
        x = Math.Clamp(x, 0f, width - 1f);
        y = Math.Clamp(y, 0f, height - 1f);
        var left = (int)x;
        var top = (int)y;
        var right = Math.Min(left + 1, width - 1);
        var bottom = Math.Min(top + 1, height - 1);
        var fractionX = x - left;
        var fractionY = y - top;
        var upper = Vector4.Lerp(Read(pixels, pitch, left, top), Read(pixels, pitch, right, top), fractionX);
        var lower = Vector4.Lerp(Read(pixels, pitch, left, bottom), Read(pixels, pitch, right, bottom), fractionX);
        return Vector4.Lerp(upper, lower, fractionY);
    }

    private static Vector4 Read(byte[] pixels, int pitch, int x, int y)
    {
        var offset = (y * pitch) + (x * BytesPerPixel);
        return new Vector4(pixels[offset], pixels[offset + 1], pixels[offset + 2], pixels[offset + 3] / 255f);
    }

    private static byte ToByte(float value)
    {
        return (byte)Math.Clamp((int)MathF.Round(value), 0, 255);
    }
}
