// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using System.Numerics;
using Vitomir.Platform.Render.Classic;

namespace Vitomir.Platform.Render.Tests;

/// <summary>
/// The model inserts draw a model whole (a player's GitHub report): the character screens' portrait and the party heads drew
/// a model's opaque and masked parts only, so a model whose body or clothes are blended stood in the window with them
/// missing (a mod's character; the shipped wraith, all blended, was not there at all). The blended parts come after
/// every model's opaque ones, ordered far first from where the camera stands in the model's own space, which is read
/// back out of the insert's transform. The still before and after: the portrait of every shipped multiplayer character
/// the same to the byte, the wraith drawn.
/// </summary>
public class SceneInsertsTests
{
    [Theory]
    [InlineData(0f)]
    [InlineData(30f)]
    [InlineData(-135f)]
    public void The_camera_is_found_in_the_model_s_own_space_from_the_portrait_s_transform(float turn)
    {
        // The portrait's camera (PortraitPass): at (0, 280, 100), looking at the chest, +Z up, near 5, far 1,000.
        var at = new Vector3(0f, 280f, 100f);
        var viewProj = Matrix4x4.CreateLookAt(at, new Vector3(0f, 0f, 64f), Vector3.UnitZ)
                       * Matrix4x4.CreatePerspectiveFieldOfView(0.47f, 256f / 238f, 5f, 1000f);
        var rotation = Matrix4x4.CreateRotationZ(turn * MathF.PI / 180f);
        var transform = rotation * viewProj;
        Matrix4x4.Invert(rotation, out var back);
        var expected = Vector3.Transform(at, back);                                  // the eye, turned back with the model
        var eye = SceneInserts.EyeOf(transform);
        Assert.True(Vector3.Distance(expected, eye) < 0.05f, $"{eye} against {expected}");
    }

    [Fact]
    public void A_transform_with_no_inverse_gives_the_origin()
    {
        Assert.Equal(Vector3.Zero, SceneInserts.EyeOf(new Matrix4x4()));
    }
}
