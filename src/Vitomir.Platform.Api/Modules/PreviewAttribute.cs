// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
namespace Vitomir.Platform.Modules;

/// <summary>
/// Marks a part of the platform's API that is the most likely to change, even in a minor version. Only one game uses a marked part
/// so far; unmarked parts are used by two of the three reference games (Classic, Reimagined, the Tactical module) or are what those
/// parts take and give (2.0's measure). No part of the API is guaranteed: the platform is young, and we do our best to keep
/// every part working from one version to the next. A module that uses a marked part is told so when it loads and by the module
/// checker, and may have to change with the platform's next minor version.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Interface | AttributeTargets.Enum
                | AttributeTargets.Method | AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Delegate,
                Inherited = false)]
public sealed class PreviewAttribute : Attribute;
