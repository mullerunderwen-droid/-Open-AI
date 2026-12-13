import java.io.*;
import java.nio.ByteBuffer;
import java.nio.ByteOrder;
import java.nio.charset.StandardCharsets;
import java.util.*;
import java.util.zip.*;

public class CanonicalApkSigner {
    private static final int LFH_SIG = 0x04034b50;
    private static final int CD_SIG = 0x02014b50;
    private static final int EOCD_SIG = 0x06054b50;
    private static final int DOS_TIME_DATE = 0x00210000; // 1980-01-01 00:00:00

    private static class CdRecord {
        short versionNeeded;
        short gpFlag;
        short method;
        int crc;
        int compSize;
        int uncompSize;
        byte[] nameBytes;
        long lfhOffset;
    }

    public static void main(String[] args) throws Exception {
        if (args.length >= 2 && "--verify-lfh".equals(args[0])) {
            verifyLfh(new File(args[1]));
            return;
        }
        boolean stripMetaInf = false;
        int argIdx = 0;
        if (args.length >= 3 && "--strip-meta-inf".equals(args[0])) {
            stripMetaInf = true;
            argIdx = 1;
        }
        if (args.length - argIdx < 2) {
            System.err.println("Usage: CanonicalApkSigner [--strip-meta-inf] <input.apk> <output.apk> | --verify-lfh <apk>");
            System.exit(1);
        }

        File srcFile = new File(args[argIdx]);
        File dstFile = new File(args[argIdx + 1]);
        if (dstFile.exists() && !dstFile.delete()) {
            throw new IOException("Failed to delete existing output: " + dstFile);
        }

        List<CdRecord> cdRecords = new ArrayList<>();
        long offset = 0L;

        try (ZipFile zf = new ZipFile(srcFile);
             BufferedOutputStream bos = new BufferedOutputStream(new FileOutputStream(dstFile), 1 << 20)) {

            List<ZipEntry> orderedEntries = new ArrayList<>();
            String[] priority = { "META-INF/MANIFEST.MF", "META-INF/CERT.SF", "META-INF/CERT.RSA" };
            Set<String> seen = new HashSet<>();

            if (!stripMetaInf) {
                for (String p : priority) {
                    ZipEntry e = zf.getEntry(p);
                    if (e != null) {
                        orderedEntries.add(e);
                        seen.add(p);
                    }
                }
            }

            Enumeration<? extends ZipEntry> en = zf.entries();
            while (en.hasMoreElements()) {
                ZipEntry e = en.nextElement();
                String name = e.getName();
                if (seen.contains(name) || name.startsWith("META-INF/")) continue;
                orderedEntries.add(e);
            }

            for (ZipEntry src : orderedEntries) {
                String name = src.getName();
                boolean isMetaInf = name.startsWith("META-INF/");
                boolean store = !isMetaInf && (name.equals("resources.arsc")
                        || (!name.toLowerCase(Locale.ROOT).endsWith(".so") && src.getMethod() == ZipEntry.STORED));

                byte[] rawData = readEntryBytes(zf, src);
                CRC32 crc32 = new CRC32();
                crc32.update(rawData);
                int crc = (int) crc32.getValue();

                byte[] nameBytes = name.getBytes(StandardCharsets.UTF_8);
                boolean isAscii = true;
                for (byte b : nameBytes) {
                    if ((b & 0x80) != 0) {
                        isAscii = false;
                        break;
                    }
                }
                short gpFlag = isAscii ? (short) 0x0000 : (short) 0x0800;

                short method;
                short versionNeeded;
                byte[] payload;
                byte[] lfhExtra;

                if (store) {
                    method = 0;
                    versionNeeded = 10;
                    payload = rawData;
                    int pad = (int) ((4L - ((offset + 30L + nameBytes.length) % 4L)) % 4L);
                    lfhExtra = new byte[pad];
                } else {
                    method = 8;
                    versionNeeded = 20;
                    payload = deflateRaw(rawData);
                    lfhExtra = new byte[0];
                }

                long lfhOffset = offset;
                ByteBuffer lfh = ByteBuffer.allocate(30).order(ByteOrder.LITTLE_ENDIAN);
                lfh.putInt(LFH_SIG);
                lfh.putShort(versionNeeded);
                lfh.putShort(gpFlag);
                lfh.putShort(method);
                lfh.putInt(DOS_TIME_DATE);
                lfh.putInt(crc);
                lfh.putInt(payload.length);
                lfh.putInt(rawData.length);
                lfh.putShort((short) nameBytes.length);
                lfh.putShort((short) lfhExtra.length);

                bos.write(lfh.array());
                bos.write(nameBytes);
                if (lfhExtra.length > 0) bos.write(lfhExtra);
                if (payload.length > 0) bos.write(payload);

                offset += 30L + nameBytes.length + lfhExtra.length + payload.length;

                CdRecord rec = new CdRecord();
                rec.versionNeeded = versionNeeded;
                rec.gpFlag = gpFlag;
                rec.method = method;
                rec.crc = crc;
                rec.compSize = payload.length;
                rec.uncompSize = rawData.length;
                rec.nameBytes = nameBytes;
                rec.lfhOffset = lfhOffset;
                cdRecords.add(rec);
            }

            long cdStart = offset;
            for (CdRecord rec : cdRecords) {
                ByteBuffer cd = ByteBuffer.allocate(46).order(ByteOrder.LITTLE_ENDIAN);
                cd.putInt(CD_SIG);
                cd.putShort((short) 20);
                cd.putShort(rec.versionNeeded);
                cd.putShort(rec.gpFlag);
                cd.putShort(rec.method);
                cd.putInt(DOS_TIME_DATE);
                cd.putInt(rec.crc);
                cd.putInt(rec.compSize);
                cd.putInt(rec.uncompSize);
                cd.putShort((short) rec.nameBytes.length);
                cd.putShort((short) 0); // cdExtraLen
                cd.putShort((short) 0); // commentLen
                cd.putShort((short) 0); // diskNum
                cd.putShort((short) 0); // internalAttr
                cd.putInt(0);           // externalAttr
                cd.putInt((int) rec.lfhOffset);

                bos.write(cd.array());
                bos.write(rec.nameBytes);
                offset += 46L + rec.nameBytes.length;
            }

            long cdSize = offset - cdStart;
            ByteBuffer eocd = ByteBuffer.allocate(22).order(ByteOrder.LITTLE_ENDIAN);
            eocd.putInt(EOCD_SIG);
            eocd.putShort((short) 0);
            eocd.putShort((short) 0);
            eocd.putShort((short) cdRecords.size());
            eocd.putShort((short) cdRecords.size());
            eocd.putInt((int) cdSize);
            eocd.putInt((int) cdStart);
            eocd.putShort((short) 0);
            bos.write(eocd.array());
        }
    }

    private static byte[] readEntryBytes(ZipFile zf, ZipEntry src) throws IOException {
        try (InputStream is = zf.getInputStream(src);
             ByteArrayOutputStream baos = new ByteArrayOutputStream()) {
            byte[] buf = new byte[65536];
            int n;
            while ((n = is.read(buf)) > 0) {
                baos.write(buf, 0, n);
            }
            return baos.toByteArray();
        }
    }

    private static byte[] deflateRaw(byte[] rawData) {
        Deflater deflater = new Deflater(Deflater.DEFAULT_COMPRESSION, true);
        try (ByteArrayOutputStream baos = new ByteArrayOutputStream(Math.max(256, rawData.length / 2))) {
            deflater.setInput(rawData);
            deflater.finish();
            byte[] buf = new byte[65536];
            while (!deflater.finished()) {
                int count = deflater.deflate(buf);
                if (count > 0) {
                    baos.write(buf, 0, count);
                } else if (deflater.needsInput()) {
                    break;
                }
            }
            return baos.toByteArray();
        } catch (IOException e) {
            throw new UncheckedIOException(e);
        } finally {
            deflater.end();
        }
    }

    private static void verifyLfh(File apkFile) throws IOException {
        try (RandomAccessFile raf = new RandomAccessFile(apkFile, "r")) {
            long len = raf.length();
            long pos = 0L;
            int idx = 0;
            String[] expectedFirst = { "META-INF/MANIFEST.MF", "META-INF/CERT.SF", "META-INF/CERT.RSA" };
            byte[] lfhBuf = new byte[30];

            while (pos + 4 <= len) {
                raf.seek(pos);
                int sig = Integer.reverseBytes(raf.readInt());
                if (sig != LFH_SIG) {
                    break;
                }
                raf.seek(pos);
                raf.readFully(lfhBuf);
                ByteBuffer bb = ByteBuffer.wrap(lfhBuf).order(ByteOrder.LITTLE_ENDIAN);
                bb.getInt(); // sig
                bb.getShort(); // versionNeeded
                short gpFlag = bb.getShort();
                short method = bb.getShort();
                bb.getInt(); // dosTime
                bb.getInt(); // crc
                long compSize = Integer.toUnsignedLong(bb.getInt());
                long uncompSize = Integer.toUnsignedLong(bb.getInt());
                int nameLen = Short.toUnsignedInt(bb.getShort());
                int extraLen = Short.toUnsignedInt(bb.getShort());

                byte[] nameBytes = new byte[nameLen];
                raf.readFully(nameBytes);
                String name = new String(nameBytes, StandardCharsets.UTF_8);

                if (idx < expectedFirst.length && !expectedFirst[idx].equals(name)) {
                    throw new IllegalStateException("Entry #" + idx + " expected " + expectedFirst[idx] + " but got " + name);
                }
                if ((gpFlag & 0x0008) != 0) {
                    throw new IllegalStateException("Data Descriptor flag (0x0008) present on entry #" + idx + " (" + name + "): gpFlag=0x" + Integer.toHexString(gpFlag & 0xFFFF));
                }
                if (uncompSize > 0 && compSize == 0) {
                    throw new IllegalStateException("Zero compressedSize for non-empty entry #" + idx + " (" + name + ")");
                }
                if (method == 0) {
                    long payloadStart = pos + 30L + nameLen + extraLen;
                    if (payloadStart % 4L != 0L) {
                        throw new IllegalStateException("STORED entry not 4-byte aligned: " + name + " at " + payloadStart);
                    }
                }

                pos += 30L + nameLen + extraLen + compSize;
                idx++;
            }

            if (idx < 3) {
                throw new IllegalStateException("APK has fewer than 3 LFH entries: " + idx);
            }

            // Check APK Signing Block magic ("APK Sig Block 42") before Central Directory
            boolean foundSigBlock = false;
            long searchStart = Math.max(pos, len - 65536L - 4096L);
            // Scan between end of LFHs (pos) and EOCD for "APK Sig Block 42"
            byte[] magic = "APK Sig Block 42".getBytes(StandardCharsets.US_ASCII);
            long scanEnd = Math.min(len, pos + 131072L);
            byte[] window = new byte[(int) Math.max(0, scanEnd - pos)];
            raf.seek(pos);
            raf.readFully(window);
            for (int i = 0; i <= window.length - magic.length; i++) {
                boolean match = true;
                for (int j = 0; j < magic.length; j++) {
                    if (window[i + j] != magic[j]) {
                        match = false;
                        break;
                    }
                }
                if (match) {
                    foundSigBlock = true;
                    break;
                }
            }
            if (!foundSigBlock) {
                throw new IllegalStateException("APK Signing Block magic not found after LFHs at offset " + pos);
            }

            System.out.println("LFH_VERIFY_OK: entries=" + idx + ", gpFlag_0x0008_count=0, apkSigBlock=true, lfhEnd=" + pos);
        }
    }
}
