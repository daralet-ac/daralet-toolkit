using System;
using System.IO;
using System.IO.Compression;
using System.Runtime.Serialization;
using System.Text;

namespace DaraletPlayer.Feed {
    /// <summary>
    /// A long reply (PlayerUiProtocol.BuildPackedMessages in daralet-ACE): its JSON gzipped, in base64. A Recipe Book is
    /// 70 KB of JSON at most, which is a few hundred chat lines as it is and about 65 packed.
    /// </summary>
    [DataContract]
    public class PackedReplyInfo {
        [DataMember(Name = "gz")] public string Gz;

        public static T Read<T>(string json) {
            var packed = Convert.FromBase64String(Json.Read<PackedReplyInfo>(json).Gz);

            using (var unzip = new GZipStream(new MemoryStream(packed), CompressionMode.Decompress))
            using (var reader = new StreamReader(unzip, Encoding.UTF8)) {
                return Json.Read<T>(reader.ReadToEnd());
            }
        }
    }
}
