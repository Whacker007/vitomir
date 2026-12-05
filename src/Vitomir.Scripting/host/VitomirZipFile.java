// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
/** A player module's script's ZipFile (AoR reads its own AoR.nob so), its file redirected (VitomirFiles). */
public class VitomirZipFile extends java.util.zip.ZipFile {
    public VitomirZipFile(String name) throws java.io.IOException { super(VitomirFiles.read(name)); }
}
