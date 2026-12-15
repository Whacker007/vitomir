// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// Compiled into every test assembly (src/Directory.Build.props): a test run's programs show no box.
using System.Runtime.CompilerServices;

namespace Vitomir.Testing;

/// <summary>
/// A test run shows no box. As a test assembly loads, it sets <c>VITOMIR_NO_BOXES=1</c> for its own process
/// (the setting <c>FailureBox.NoBoxesSetting</c> names), so every program a test starts inherits it and writes its
/// error to its log and its output instead of a box that waits for a click: a refusal a test provokes on purpose
/// (the playing host's shortcut without the developer's switch) once held every run until someone clicked OK. A run
/// that has set it already keeps its own value.
/// </summary>
static class TestRunsShowNoBoxes
{
    [ModuleInitializer]
    internal static void Set()
    {
        if (Environment.GetEnvironmentVariable("VITOMIR_NO_BOXES") is null) Environment.SetEnvironmentVariable("VITOMIR_NO_BOXES", "1");
    }
}
