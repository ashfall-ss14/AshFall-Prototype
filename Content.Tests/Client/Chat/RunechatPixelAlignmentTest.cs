using System.Numerics;
using Content.Client.Ashfall.Chat;
using NUnit.Framework;
using Robust.Shared.Maths;

namespace Content.Tests.Client.Chat;

[TestFixture]
public sealed class RunechatPixelAlignmentTest
{
    [TestCase(1f, 10)]
    [TestCase(1.25f, 10)]
    [TestCase(1.375f, 13)]
    [TestCase(1.75f, 31)]
    [TestCase(1.3f, 3)]
    public void RoundsToNearestPixelBeforeLayoutTruncation(float scale, int pixel)
    {
        var position = new Vector2(pixel - 0.25f, -pixel + 0.25f) / scale;

        var snapped = RunechatSpeechBubble.SnapToPhysicalPixels(position, scale);

        Assert.That((Vector2i) (snapped * scale), Is.EqualTo(new Vector2i(pixel, -pixel)));
    }
}
