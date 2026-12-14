using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace CatMergeTown.Economy
{
    /// <summary>
    /// 구글 플레이 영수증 확인: 구글이 개인 키로 서명한 내용을 우리 앱의 공개 키로 검사한다 (SHA1 + RSA, 구글 결제 규격).
    /// 서명이 맞고 패키지·상품이 같고 "구매 완료" 상태일 때만 true.
    /// </summary>
    public static class GoogleReceipt
    {
        [Serializable] private sealed class Unified { public string Payload; }
        [Serializable] private sealed class Payload { public string json; public string signature; }

        [Serializable]
        public sealed class Purchase
        {
            public string orderId;
            public string packageName;
            public string productId;
            public int purchaseState;
            public string purchaseToken;
        }

        public static bool TryVerify(string unifiedReceipt, string publicKeyBase64, string packageName, string productId,
            out Purchase purchase, out string error)
        {
            purchase = null;
            error = null;
            try
            {
                var unified = JsonUtility.FromJson<Unified>(unifiedReceipt);
                var payload = JsonUtility.FromJson<Payload>(unified.Payload);
                if (!VerifySignature(payload.json, payload.signature, publicKeyBase64)) { error = "서명이 맞지 않음"; return false; }
                var p = JsonUtility.FromJson<Purchase>(payload.json);
                if (p.packageName != packageName) { error = "다른 앱의 영수증"; return false; }
                if (p.productId != productId) { error = "다른 상품의 영수증"; return false; }
                if (p.purchaseState != 0) { error = "구매 완료 상태가 아님"; return false; }
                if (string.IsNullOrEmpty(p.purchaseToken)) { error = "구매 번호 없음"; return false; }
                purchase = p;
                return true;
            }
            catch (Exception e) // 깨진 영수증·키는 모두 "확인 실패"
            {
                error = e.GetType().Name;
                return false;
            }
        }

        public static bool VerifySignature(string text, string signatureBase64, string publicKeyBase64)
        {
            using (var rsa = new RSACryptoServiceProvider())
            {
                rsa.ImportParameters(ParsePublicKey(Convert.FromBase64String(publicKeyBase64.Trim())));
                using (var sha1 = SHA1.Create())
                    return rsa.VerifyHash(sha1.ComputeHash(Encoding.UTF8.GetBytes(text)),
                        CryptoConfig.MapNameToOID("SHA1"), Convert.FromBase64String(signatureBase64));
            }
        }

        /// <summary>X.509 SubjectPublicKeyInfo (DER) → RSA 공개 키. 유니티 런타임의 ImportSubjectPublicKeyInfo 는 기기에서 지원되지 않을 수 있다.</summary>
        public static RSAParameters ParsePublicKey(byte[] der)
        {
            using (var r = new BinaryReader(new MemoryStream(der)))
            {
                Enter(r, 0x30);
                int algorithm = Enter(r, 0x30);
                r.ReadBytes(algorithm);
                Enter(r, 0x03);
                r.ReadByte(); // 안 쓰는 비트 수 (0)
                Enter(r, 0x30);
                return new RSAParameters { Modulus = Integer(r), Exponent = Integer(r) };
            }
        }

        private static int Enter(BinaryReader r, byte tag)
        {
            if (r.ReadByte() != tag) throw new FormatException("DER");
            int n = r.ReadByte();
            if (n < 0x80) return n;
            int bytes = n & 0x7f, length = 0;
            if (bytes == 0 || bytes > 4) throw new FormatException("DER");
            for (int i = 0; i < bytes; i++) length = (length << 8) | r.ReadByte();
            return length;
        }

        private static byte[] Integer(BinaryReader r)
        {
            var v = r.ReadBytes(Enter(r, 0x02));
            if (v.Length < 2 || v[0] != 0) return v;
            var trimmed = new byte[v.Length - 1]; // 앞의 부호 0 을 뺀다
            Array.Copy(v, 1, trimmed, 0, trimmed.Length);
            return trimmed;
        }
    }
}
