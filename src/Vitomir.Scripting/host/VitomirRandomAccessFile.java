// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
/** A player module's script's RandomAccessFile, its file redirected (VitomirFiles): read where reads are, else written where writes go. */
public class VitomirRandomAccessFile extends java.io.RandomAccessFile {
    public VitomirRandomAccessFile(String name, String mode) throws java.io.IOException { super("r".equals(mode) ? VitomirFiles.read(name) : VitomirFiles.write(name), mode); }
    public VitomirRandomAccessFile(java.io.File file, String mode) throws java.io.IOException { super("r".equals(mode) ? VitomirFiles.read(file) : VitomirFiles.write(file), mode); }
}
