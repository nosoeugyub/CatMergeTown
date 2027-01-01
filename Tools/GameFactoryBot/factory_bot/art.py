"""🎨 아트 총괄: 아트 리소스를 Unity 프로젝트에 넣고 main 에 커밋한다.

흐름: Drive 05_자료/<세트> 또는 Discord 첨부 → 작업 브랜치(task/ART-<세트>) 의 Assets/CatMergeTown/Art/<분류>/ 에 복사
     → Unity 검증(컴파일·.meta 생성) → 커밋 → main 반영.
PNG 가 2D 스프라이트로 들어가도록 Art 폴더 임포트 규칙(에디터 스크립트)을 처음 한 번 함께 넣는다.
"""
from __future__ import annotations

import re
from dataclasses import dataclass
from pathlib import Path

from . import devpipe

# Drive 세트 폴더 이름(버전 제외) → 프로젝트 안 분류 폴더
ART_MAP = {
    "아이콘": "Items", "캐릭터": "Characters", "UI": "UI", "이펙트": "Effects",
    "사운드": "Audio", "복구장면": "Restore", "로비": "Lobby", "오프닝": "Opening",
}
SKIP = re.compile(r"(모아보기|_sheet)", re.I)
ALLOWED = (".png", ".jpg", ".jpeg", ".wav", ".ogg", ".mp3", ".psd", ".fbx", ".glb", ".anim", ".mat")

IMPORT_RULES = '''using UnityEditor;
using UnityEngine;

namespace CatMergeTown.EditorTools
{
    /// <summary>Assets/CatMergeTown/Art 아래 이미지를 2D 스프라이트로, 사운드를 기본 설정으로 가져온다 (아트 총괄 봇이 추가).</summary>
    public class ArtImportRules : AssetPostprocessor
    {
        const string ArtRoot = "Assets/CatMergeTown/Art/";

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(ArtRoot)) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.alphaIsTransparency = true;
            ti.mipmapEnabled = false;
            ti.spritePixelsPerUnit = assetPath.Contains("/Restore/") || assetPath.Contains("/Lobby/") || assetPath.Contains("/Opening/") ? 200 : 100;
        }

        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(ArtRoot)) return;
            var ai = (AudioImporter)assetImporter;
            var s = ai.defaultSampleSettings;
            s.loadType = assetPath.Contains("/bgm_") ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
            ai.defaultSampleSettings = s;
        }
    }
}
'''


@dataclass
class ArtFile:
    name: str
    data: bytes


def category_for(set_name: str) -> str:
    base = re.sub(r"_v\d+$", "", set_name)
    return ART_MAP.get(base, re.sub(r"[^A-Za-z0-9]+", "", base) or "Misc")


def safe_id(set_name: str) -> str:
    cat = category_for(set_name)
    ver = re.search(r"_v(\d+)$", set_name)
    return f"ART-{cat}" + (f"-v{ver.group(1)}" if ver else "")


async def ensure_art_worktree(cfg: devpipe.DevConfig, art_id: str) -> Path:
    wt = cfg.worktree(art_id)
    cfg.worktree_root.mkdir(parents=True, exist_ok=True)
    await devpipe.git(cfg.repo, "fetch", "origin", "main", timeout=600)
    if (wt / ".git").exists():
        await devpipe.git(wt, "reset", "--hard", "origin/main")
        await devpipe.git(wt, "clean", "-fd")
        return wt
    await devpipe.add_sparse_worktree(cfg, cfg.branch(art_id), wt)
    return wt


def place_files(cfg: devpipe.DevConfig, wt: Path, category: str, files: list[ArtFile]) -> tuple[list[str], list[str]]:
    """파일을 Art/<분류>/ 에 쓰고 (넣은 것, 건너뛴 것) 이름 목록을 돌려준다. 임포트 규칙 스크립트도 없으면 추가."""
    dst_dir = wt / cfg.code_root / "Art" / category
    dst_dir.mkdir(parents=True, exist_ok=True)
    put, skipped = [], []
    for f in files:
        if SKIP.search(f.name) or not f.name.lower().endswith(ALLOWED):
            skipped.append(f.name)
            continue
        (dst_dir / f.name).write_bytes(f.data)
        put.append(f.name)
    rules = wt / cfg.code_root / "Scripts" / "Editor" / "ArtImportRules.cs"
    if not rules.exists():
        rules.parent.mkdir(parents=True, exist_ok=True)
        rules.write_text(IMPORT_RULES.replace("Assets/CatMergeTown", cfg.code_root)
                         .replace("namespace CatMergeTown", "namespace " + cfg.code_root.rsplit("/", 1)[-1]), encoding="utf-8")
        put.append("Scripts/Editor/ArtImportRules.cs (임포트 규칙)")
    return put, skipped
