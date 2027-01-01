// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// Vitomir's own: the render scale's Auto, the world drawn smaller while the GPU can't keep within the frame's budget.

namespace Vitomir.Platform.Render;

/// <summary>
/// The render scale's Auto (<see cref="GraphicsChoice.AutoRenderScale"/>): the share of the picture the world is drawn at, from
/// <see cref="Most"/> down to <see cref="Least"/> a <see cref="Step"/> at a time, by the frames' times against a budget (the way the
/// engines that do it work: the last frames' GPU time against a frame budget). SDL's GPU has no timestamp queries, so the GPU is
/// judged the limit when a frame is over the budget while the processor's own part of it (the frame less its wait for the GPU) is
/// within it: a frame slow for the processor is not helped by fewer pixels. The share goes down after <see cref="SlowFrames"/> slow
/// frames in a row; up only after <see cref="FastFrames"/> in a row that would still fit with the next step's pixels, so it doesn't
/// go back and forth between two; and never twice within <see cref="FramesBetween"/> frames. The first <see cref="SettleFrames"/>
/// frames (the start's loading) and any frame over a second (a dragged window, a hitch) are not counted.
/// </summary>
public sealed class AutoRenderScale(double budgetMs)
{
    /// <summary>The share's bounds and its step, in per cent of each side.</summary>
    public const int Most = 100, Least = 50, Step = 10;

    /// <summary>Slow frames in a row before a step down; fast ones before a step up; frames between two changes; frames not counted at the start.</summary>
    public const int SlowFrames = 6, FastFrames = 90, FramesBetween = 30, SettleFrames = 120;

    /// <summary>The frame's budget: 1000 / the frame rate aimed at, ms.</summary>
    public double BudgetMs { get; set; } = budgetMs;

    /// <summary>The share of each side the world is drawn at now, in per cent.</summary>
    public int Percent { get; private set; } = Most;

    int slow, fast, seen, since = FramesBetween;

    /// <summary>
    /// One shown frame: <paramref name="frameMs"/> since the one before, <paramref name="waitedMs"/> of it waiting for the GPU (the
    /// swapchain). Returns whether the share changed (then drawn from the next frame).
    /// </summary>
    public bool Frame(double frameMs, double waitedMs)
    {
        if (seen < SettleFrames) { seen++; return false; }                                   // the start's frames
        since++;
        if (frameMs <= 0 || frameMs > 1000) { slow = fast = 0; return false; }              // a hitch: not the GPU's measure
        double processorMs = Math.Max(0, frameMs - waitedMs);
        slow = frameMs > BudgetMs * 1.05 && processorMs < BudgetMs * 0.9 ? slow + 1 : 0;
        double grown = (Percent + Step) / (double)Percent;
        fast = Percent < Most && frameMs * grown * grown < BudgetMs * 0.9 ? fast + 1 : 0;
        if (since < FramesBetween) return false;
        if (slow >= SlowFrames && Percent > Least) return Change(Math.Max(Least, Percent - Step));
        if (fast >= FastFrames) return Change(Math.Min(Most, Percent + Step));
        return false;
    }

    bool Change(int percent)
    {
        Percent = percent;
        slow = fast = since = 0;
        return true;
    }
}
