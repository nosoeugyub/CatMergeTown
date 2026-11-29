using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace CatMergeTown.Save
{
    /// <summary>저장 파일을 읽고 쓰는 곳 (기기 파일 / 테스트용 메모리).</summary>
    public interface ISaveStorage
    {
        /// <summary>
        /// 저장본을 읽는다. accept 가 받아들이는 첫 저장본(본 파일 → 백업 순)을 돌려준다. 없으면 false.
        /// </summary>
        bool TryRead(Predicate<string> accept, out string text);

        /// <summary>저장본을 통째로 바꾼다. 실패하면 예외 — 이전 저장본은 그대로 남아야 한다.</summary>
        void Write(string text);

        /// <summary>저장본을 모두 지운다 (디버그 메뉴·테스트).</summary>
        void Delete();
    }

    /// <summary>
    /// 기기 파일 저장 (메커닉 §저장 "임시 파일에 쓰고 바꿔치기").
    /// 1. 새 내용을 save.json.tmp 에 쓰고 디스크까지 내린다(Flush).
    /// 2. 다 쓴 임시 파일로 save.json 을 바꿔치기한다. 바꾸기 전 저장본은 save.json.bak 으로 남긴다.
    /// 쓰는 도중(1번) 꺼지면 save.json 은 건드리지 않았으므로 직전 저장본이 그대로 로드된다.
    /// 읽기는 save.json → save.json.bak 순으로, 내용 확인(accept)을 통과한 것을 쓴다. 남은 .tmp 는 읽지 않는다.
    /// </summary>
    public class AtomicFileSaveStorage : ISaveStorage
    {
        public string Path { get; }
        public string TempPath => Path + ".tmp";
        public string BackupPath => Path + ".bak";

        public AtomicFileSaveStorage(string path)
        {
            if (string.IsNullOrEmpty(path)) throw new ArgumentException("저장 경로가 비었다", nameof(path));
            Path = path;
        }

        public bool TryRead(Predicate<string> accept, out string text)
        {
            foreach (var file in new[] { Path, BackupPath })
            {
                if (!TryReadFile(file, out text)) continue;
                if (accept == null || accept(text)) return true;
                Debug.LogWarning($"[CatMergeTown] 저장 파일이 깨져 있어 건너뛴다: {file}");
            }
            text = null;
            return false;
        }

        public void Write(string text)
        {
            var dir = System.IO.Path.GetDirectoryName(Path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            byte[] bytes = new UTF8Encoding(false).GetBytes(text ?? "");
            WriteTempFile(TempPath, bytes); // 1. 임시 파일 (여기서 꺼지면 본 파일은 그대로)
            Swap();                         // 2. 바꿔치기
        }

        public void Delete()
        {
            foreach (var file in new[] { Path, TempPath, BackupPath })
                if (File.Exists(file)) File.Delete(file);
        }

        /// <summary>임시 파일을 처음부터 새로 쓰고 디스크까지 내린다. 테스트는 이것을 덮어써 "쓰는 도중 종료"를 흉내 낸다.</summary>
        protected virtual void WriteTempFile(string tempPath, byte[] bytes)
        {
            using (var fs = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                fs.Write(bytes, 0, bytes.Length);
                fs.Flush(true);
            }
        }

        private void Swap()
        {
            if (!File.Exists(Path))
            {
                File.Move(TempPath, Path);
                return;
            }
            try
            {
                File.Replace(TempPath, Path, BackupPath, true);
            }
            catch (Exception e) when (e is PlatformNotSupportedException || e is IOException || e is UnauthorizedAccessException)
            {
                // File.Replace 를 못 쓰는 환경: 본 파일을 백업으로 복사한 뒤 바꾼다 (중간에 꺼져도 백업이 남는다).
                File.Copy(Path, BackupPath, true);
                File.Delete(Path);
                File.Move(TempPath, Path);
            }
        }

        private static bool TryReadFile(string file, out string text)
        {
            text = null;
            try
            {
                if (!File.Exists(file)) return false;
                text = File.ReadAllText(file, Encoding.UTF8);
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning($"[CatMergeTown] 저장 파일을 읽지 못했다: {file} ({e.Message})");
                return false;
            }
        }
    }

    /// <summary>메모리 저장 (테스트용). 같은 인스턴스를 다시 열면 "앱 재실행"과 같다.</summary>
    public sealed class MemorySaveStorage : ISaveStorage
    {
        public string Text { get; private set; }
        public int WriteCount { get; private set; }

        public bool TryRead(Predicate<string> accept, out string text)
        {
            text = Text;
            return text != null && (accept == null || accept(text));
        }

        public void Write(string text)
        {
            Text = text;
            WriteCount++;
        }

        public void Delete() => Text = null;
    }
}
