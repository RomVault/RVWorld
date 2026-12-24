using System;
using System.IO;
using System.Text;
using Compress.Support.Compression.LZMA;

namespace Compress.SevenZip.Structure
{
    public class Header
    {
        public StreamsInfo StreamsInfo;
        public FileInfo FileInfo;

        public void Read(BinaryReader br)
        {
            for (; ; )
            {
                HeaderProperty hp = (HeaderProperty)br.ReadByte();
                switch (hp)
                {
                    case HeaderProperty.kMainStreamsInfo:
                        StreamsInfo = new StreamsInfo();
                        StreamsInfo.Read(br);
                        break;

                    case HeaderProperty.kFilesInfo:
                        FileInfo = new FileInfo();
                        FileInfo.Read(br);
                        break;

                    case HeaderProperty.kEnd:
                        return;

                    default:
                        throw new Exception(hp.ToString());
                }
            }
        }


        public void WriteHeader(BinaryWriter bw)
        {
            bw.Write((byte)HeaderProperty.kHeader);
            StreamsInfo.Write(bw);
            FileInfo.Write(bw);
            bw.Write((byte)HeaderProperty.kEnd);
        }

        private static bool IsEncrypted(StreamsInfo streams)
        {
            return streams?.Folders != null && Array.Exists(streams.Folders,
                folder => Array.Exists(folder.Coders, coder => coder.DecoderType == DecompressType.AES));
        }

        public static ZipReturn ReadHeaderOrPackedHeader(Stream stream, long baseOffset, out Header header)
        {
            header = null;

            using BinaryReader br = new(stream, Encoding.UTF8, true);
            HeaderProperty hp = (HeaderProperty)br.ReadByte();
            switch (hp)
            {
                case HeaderProperty.kEncodedHeader:
                    {
                        StreamsInfo streamsInfo = new();
                        streamsInfo.Read(br);

                        if (IsEncrypted(streamsInfo))
                            return ZipReturn.ZipPasswordRequired;

                        if (streamsInfo.Folders.Length > 1)
                        {
                            return ZipReturn.ZipUnsupportedCompression;
                        }

                        Folder firstFolder = streamsInfo.Folders[0];
                        if (firstFolder.Coders.Length > 1)
                        {
                            return ZipReturn.ZipUnsupportedCompression;
                        }

                        byte[] method = firstFolder.Coders[0].Method;
                        if (!((method.Length == 3) && (method[0] == 3) && (method[1] == 1) && (method[2] == 1))) // LZMA
                        {
                            return ZipReturn.ZipUnsupportedCompression;
                        }

                        stream.Seek(baseOffset + (long)streamsInfo.PackPosition, SeekOrigin.Begin);
                        using (LzmaStream decoder = new(firstFolder.Coders[0].Properties, stream))
                        {
                            ZipReturn zr = ReadHeaderOrPackedHeader(decoder, baseOffset, out header);
                            if (zr != ZipReturn.ZipGood)
                            {
                                return zr;
                            }
                        }

                        return ZipReturn.ZipGood;
                    }

                case HeaderProperty.kHeader:
                    {
                        header = new Header();
                        header.Read(br);
                        return IsEncrypted(header.StreamsInfo) ? ZipReturn.ZipPasswordRequired : ZipReturn.ZipGood;
                    }
            }

            return ZipReturn.ZipCentralDirError;
        }

        public void Report(ref StringBuilder sb)
        {
            sb.AppendLine("Header");
            sb.AppendLine("------");
            if (StreamsInfo == null)
            {
                sb.AppendLine("StreamsInfo == null");
            }
            else
            {
                StreamsInfo.Report(ref sb);
            }

            if (FileInfo == null)
            {
                sb.AppendLine("FileInfo == null");
            }
            else
            {
                FileInfo.Report(ref sb);
            }
        }
    }
}