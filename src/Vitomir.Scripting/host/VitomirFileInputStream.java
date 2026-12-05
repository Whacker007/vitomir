// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
/** A player module's script's FileInputStream, its file redirected (VitomirFiles). */
public class VitomirFileInputStream extends java.io.FileInputStream {
    public VitomirFileInputStream(String name) throws java.io.FileNotFoundException { super(VitomirFiles.read(name)); }
    public VitomirFileInputStream(java.io.File file) throws java.io.FileNotFoundException { super(VitomirFiles.read(file)); }
}
