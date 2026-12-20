// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
using Vitomir.Engine.Ui;
using Xunit;

namespace Vitomir.Engine.Tests;

/// <summary>
/// The character screens' model window under the mouse (Vitomir's own): a left drag inside it turns the character, and goes on
/// past its edge until the button comes up; the wheel inside it zooms from the whole character to the face; a click or the wheel
/// elsewhere, or while no character is shown there, is the screen's as before.
/// </summary>
public class PortraitMouseTests
{
    sealed class View : IPortraitView
    {
        public float Turn { get; set; }
        public float Zoom { get; set; }
    }

    // The menus' pointer counts up from the bottom; the window's place is counted down from the top.
    static float Up(float down) => UiAssets.Height - 1 - down;

    const float InX = PortraitPass.ViewX + 100;
    static readonly float InY = Up(PortraitPass.ViewY + 100);

    [Fact]
    public void A_drag_inside_the_window_turns_the_character_and_goes_on_past_its_edge_until_the_button_comes_up()
    {
        var view = new View();
        var mouse = new PortraitMouse(view, () => true);
        Assert.True(mouse.Press(InX, InY));
        mouse.Move(InX + 20, InY);
        Assert.Equal(20 * PortraitMouse.DegreesPerPixel, view.Turn, 3);
        mouse.Move(InX - 400, InY + 300);                      // far outside the window, the button still down
        Assert.Equal(-400 * PortraitMouse.DegreesPerPixel, view.Turn, 3);
        mouse.Release();
        mouse.Move(InX + 100, InY);
        Assert.Equal(-400 * PortraitMouse.DegreesPerPixel, view.Turn, 3);
        Assert.False(mouse.Dragging);
    }

    [Fact]
    public void A_click_outside_the_window_or_with_no_character_shown_is_the_screen_s()
    {
        var view = new View();
        Assert.False(new PortraitMouse(view, () => true).Press(PortraitPass.ViewX - 1, InY));
        Assert.False(new PortraitMouse(view, () => true).Press(InX, Up(PortraitPass.ViewY + PortraitPass.ViewH)));
        var hidden = new PortraitMouse(view, () => false);
        Assert.False(hidden.Press(InX, InY));
        hidden.Move(InX + 50, InY);
        Assert.Equal(0f, view.Turn);
    }

    [Fact]
    public void The_wheel_inside_the_window_zooms_in_steps_between_the_whole_character_and_the_face()
    {
        var view = new View();
        var mouse = new PortraitMouse(view, () => true);
        Assert.True(mouse.Wheel(+1, InX, InY));
        Assert.Equal(PortraitMouse.ZoomStep, view.Zoom, 3);
        for (int i = 0; i < 20; i++) mouse.Wheel(+1, InX, InY);
        Assert.Equal(1f, view.Zoom);
        for (int i = 0; i < 20; i++) mouse.Wheel(-1, InX, InY);
        Assert.Equal(PortraitMouse.ZoomOut, view.Zoom);                     // past the whole character, out to twice as far
        Assert.False(mouse.Wheel(+1, PortraitPass.ViewX + PortraitPass.ViewW + 5, InY));   // over the lists beside it
        Assert.False(new PortraitMouse(view, () => false).Wheel(+1, InX, InY));
        Assert.Equal(PortraitMouse.ZoomOut, view.Zoom);
    }

    [Fact]
    public void The_middle_button_in_the_window_puts_the_turn_and_the_zoom_back_to_the_start()
    {
        var view = new View { Turn = 75f, Zoom = -0.5f };
        var mouse = new PortraitMouse(view, () => true);
        Assert.False(mouse.Middle(PortraitPass.ViewX + PortraitPass.ViewW + 5, InY));       // over the lists beside it: the screen's
        Assert.Equal((75f, -0.5f), (view.Turn, view.Zoom));
        Assert.False(new PortraitMouse(view, () => false).Middle(InX, InY));                // no character shown
        Assert.True(mouse.Press(InX, InY));
        Assert.True(mouse.Middle(InX, InY));
        Assert.Equal((0f, 0f), (view.Turn, view.Zoom));
        mouse.Move(InX + 40, InY);                                                           // the drag under way is over too
        Assert.Equal(0f, view.Turn);
    }

    /// <summary>
    /// Where a player points, through the window's pixels as the menus take them (<see cref="StatusBar.FromWindow(float, float, int, int, UiLayoutMode)"/>,
    /// which counts up from the bottom): the character's head, its middle and its feet are all in the window, and the lists
    /// beside it, the stats under it and the title over it are not. 2.0.1's first build tested the pointer's height against
    /// the window's place counted from the top, so only the window's lowest part took the mouse.
    /// </summary>
    [Theory]
    [InlineData(UiLayoutMode.Wide, 2560, 1440)]
    [InlineData(UiLayoutMode.Wide, 1920, 1200)]
    [InlineData(UiLayoutMode.Stretch, 640, 480)]
    [InlineData(UiLayoutMode.Fit, 2560, 1080)]
    public void Every_part_of_the_window_as_drawn_takes_the_mouse_and_nothing_beside_it_does(UiLayoutMode mode, int width, int height)
    {
        var map = UiLayout.On(width, height, mode, SheetSeat.Bottom);
        (float X, float Y) Pixel(float sheetX, float sheetDown) => (map.X + sheetX * map.ScaleX, map.Y + sheetDown * map.ScaleY);
        bool Over(float sheetX, float sheetDown)
        {
            var (px, py) = Pixel(sheetX, sheetDown);
            var (x, y) = StatusBar.FromWindow(px, py, width, height, mode);
            return PortraitMouse.Over(x, y);
        }
        float middleX = PortraitPass.ViewX + PortraitPass.ViewW / 2f;
        foreach (float down in new[] { PortraitPass.ViewY + 10f, PortraitPass.ViewY + PortraitPass.ViewH / 2f, PortraitPass.ViewY + PortraitPass.ViewH - 10f })
            Assert.True(Over(middleX, down), $"{mode} {width}x{height}: {down} down the sheet");
        Assert.False(Over(middleX, PortraitPass.ViewY - 10f));                                   // the title over it
        Assert.False(Over(middleX, PortraitPass.ViewY + PortraitPass.ViewH + 10f));              // the stats under it
        Assert.False(Over(PortraitPass.ViewX + PortraitPass.ViewW + 10f, PortraitPass.ViewY + 50f));   // the list beside it
    }
}
