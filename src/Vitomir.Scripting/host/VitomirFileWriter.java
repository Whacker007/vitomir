// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
/** A player module's script's FileWriter, its file redirected (VitomirFiles). */
public class VitomirFileWriter extends java.io.FileWriter {
    public VitomirFileWriter(String name) throws java.io.IOException { super(VitomirFiles.write(name)); }
    public VitomirFileWriter(String name, boolean append) throws java.io.IOException { super(VitomirFiles.write(name), append); }
    public VitomirFileWriter(java.io.File file) throws java.io.IOException { super(VitomirFiles.write(file)); }
}
