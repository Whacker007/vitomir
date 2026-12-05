// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
/** A player module's script's FileOutputStream, its file redirected (VitomirFiles). */
public class VitomirFileOutputStream extends java.io.FileOutputStream {
    public VitomirFileOutputStream(String name) throws java.io.IOException { super(VitomirFiles.write(name)); }
    public VitomirFileOutputStream(String name, boolean append) throws java.io.IOException { super(VitomirFiles.write(name), append); }
    public VitomirFileOutputStream(java.io.File file) throws java.io.IOException { super(VitomirFiles.write(file)); }
}
