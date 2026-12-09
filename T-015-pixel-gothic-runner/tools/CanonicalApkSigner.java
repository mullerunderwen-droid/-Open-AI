import java.io.*;
import java.util.*;
import java.util.zip.*;

public class CanonicalApkSigner {
    public static void main(String[] args) throws Exception {
        if (args.length < 2) {
            System.err.println("Usage: CanonicalApkSigner <input.apk> <output.apk>");
            System.exit(1);
        }
        File srcFile = new File(args[0]);
        File dstFile = new File(args[1]);
        if (dstFile.exists()) dstFile.delete();

        try (ZipFile zf = new ZipFile(srcFile);
             ZipOutputStream zos = new ZipOutputStream(new BufferedOutputStream(new FileOutputStream(dstFile)))) {

            String[] priority = { "META-INF/MANIFEST.MF", "META-INF/CERT.SF", "META-INF/CERT.RSA" };
            Set<String> seen = new HashSet<>();

            for (String p : priority) {
                ZipEntry e = zf.getEntry(p);
                if (e != null) {
                    writeEntry(zf, e, zos, false);
                    seen.add(p);
                }
            }

            Enumeration<? extends ZipEntry> en = zf.entries();
            while (en.hasMoreElements()) {
                ZipEntry e = en.nextElement();
                String name = e.getName();
                if (seen.contains(name) || name.startsWith("META-INF/")) continue;
                boolean store = name.equals("resources.arsc")
                        || name.toLowerCase(Locale.ROOT).endsWith(".so")
                        || e.getMethod() == ZipEntry.STORED;
                writeEntry(zf, e, zos, store);
            }
        }
    }

    private static void writeEntry(ZipFile zf, ZipEntry src, ZipOutputStream zos, boolean store) throws IOException {
        byte[] data;
        try (InputStream is = zf.getInputStream(src); ByteArrayOutputStream baos = new ByteArrayOutputStream()) {
            byte[] buf = new byte[65536];
            int n;
            while ((n = is.read(buf)) > 0) baos.write(buf, 0, n);
            data = baos.toByteArray();
        }
        ZipEntry dst = new ZipEntry(src.getName());
        dst.setTime(src.getTime());
        if (store) {
            dst.setMethod(ZipEntry.STORED);
            dst.setSize(data.length);
            dst.setCompressedSize(data.length);
            CRC32 crc = new CRC32();
            crc.update(data);
            dst.setCrc(crc.getValue());
        } else {
            dst.setMethod(ZipEntry.DEFLATED);
        }
        zos.putNextEntry(dst);
        zos.write(data);
        zos.closeEntry();
    }
}
