// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
/** A player module's script's java.io.File, its path redirected (VitomirFiles). */
public class VitomirFile extends java.io.File {
    public VitomirFile(String path) { super(VitomirFiles.open(path)); }
    public VitomirFile(String parent, String child) { super(VitomirFiles.open(parent == null ? child : parent + "/" + child)); }
    public VitomirFile(java.io.File parent, String child) { super(VitomirFiles.open(parent == null ? child : parent.getPath() + "/" + child)); }
}
