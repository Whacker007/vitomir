// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
/** **The files a player module's script may open** (1.2.0, scripts in modules). A module's script class is rewritten as it
 *  loads (ScriptSandbox) so that every file it names goes through here: its java.io and java.util.zip constructors become this
 *  folder's Vitomir* ones, which hand the path they were given to read, write or open first.
 *
 *  A script sees the game's folder as 1.1 did (it opens "AoR\Config\config.txt"), and Vitomir answers from the script modules'
 *  own folders, the last module in the load order first: a file is read from a module's data folder (what its scripts wrote,
 *  in the player's user data) or else its Files folder (what it shipped); a file is written to the data folder of the module
 *  that has the path's first folder, or else the last module's. A path outside those folders (an absolute one anywhere else,
 *  or one climbing out with "..") is refused with a SecurityException that names it.
 *
 *  JDK 1.1 API only, as ScriptHost: it is compiled with the scripts at either level. */
import java.io.File;

public final class VitomirFiles {
    private VitomirFiles() { }

    /** The script modules' Files folders and their data folders, the last module in the load order first. */
    static String[] reads = new String[0], writes = new String[0];

    /** Set by the engine when the scripts start (ScriptRuntime): each module's Files folder and its data folder. */
    public static void configure(String[] readFolders, String[] writeFolders) {
        reads = readFolders;
        writes = writeFolders;
    }

    /** The path relative to the game's folder a script means, or a SecurityException. */
    static String relative(String path) {
        if (path == null) throw new NullPointerException("a file's name");
        String p = path.replace('\\', '/');
        String[] roots = new String[reads.length + writes.length];
        System.arraycopy(reads, 0, roots, 0, reads.length);
        System.arraycopy(writes, 0, roots, reads.length, writes.length);
        boolean absolute = p.startsWith("/") || (p.length() > 1 && p.charAt(1) == ':');
        if (absolute) {
            String found = null;
            for (int i = 0; i < roots.length && found == null; i++) {
                String root = roots[i].replace('\\', '/');
                if (!root.endsWith("/")) root = root + "/";
                if (p.regionMatches(true, 0, root, 0, root.length())) found = p.substring(root.length());
            }
            if (found == null) throw refused(path);
            p = found;
        }
        while (p.startsWith("./")) p = p.substring(2);
        String check = "/" + p + "/";
        if (check.indexOf("/../") >= 0 || roots.length == 0) throw refused(path);
        return p;
    }

    static SecurityException refused(String path) {
        return new SecurityException("Vitomir: a module's script may open files only in its own folders, not " + path);
    }

    static String join(String root, String rel) {
        return new File(root, rel.replace('/', File.separatorChar)).getPath();
    }

    /** Where a file a script reads is: a module's data folder's, else its Files folder's, else (missing) the last module's data folder's. */
    public static String read(String path) {
        String rel = relative(path);
        for (int i = 0; i < writes.length; i++) {
            if (new File(join(writes[i], rel)).exists()) return join(writes[i], rel);
            if (new File(join(reads[i], rel)).exists()) return join(reads[i], rel);
        }
        return join(writes[0], rel);
    }

    /** Where a file a script writes goes: the data folder of the module that has the path's first folder, else the last module's. */
    public static String write(String path) {
        String rel = relative(path);
        int slash = rel.indexOf('/');
        String top = slash < 0 ? null : rel.substring(0, slash);
        int at = 0;
        if (top != null)
            for (int i = writes.length - 1; i >= 0; i--)
                if (new File(join(writes[i], top)).exists() || new File(join(reads[i], top)).exists()) at = i;
        String target = join(writes[at], rel);
        String parent = new File(target).getParent();      // JDK 1.1 has getParent, not getParentFile (1.2)
        if (parent != null) new File(parent).mkdirs();
        return target;
    }

    /** A java.io.File a script makes: where a read would find it, or else where a write would put it. */
    public static String open(String path) {
        String found = read(path);
        return new File(found).exists() ? found : write(path);
    }

    /** A File the script holds (made by Vitomir's own constructors, or from one of them), for reading. */
    public static String read(File file) { return read(file.getPath()); }

    /** A File the script holds, for writing. */
    public static String write(File file) { return write(file.getPath()); }
}
