"""🏗️ 빌드 담당: Jenkins 로 AOS(Android) 빌드를 뽑는다.

- 설정: config/ai.yaml 의 build: (기본값) + data/build.json (Discord `/빌드설정` 으로 바꾼 값, 우선)
- 인증: .env 의 JENKINS_USER / JENKINS_API_TOKEN (봇은 값을 기록·출력하지 않는다)
- Jenkins 작업 정의: Tools/Jenkins/Jenkinsfile.aos → `python -m factory_bot jenkins-setup` 으로 생성/갱신
"""
from __future__ import annotations

import asyncio
import json
import os
import subprocess
import time
from dataclasses import dataclass, field
from pathlib import Path
from typing import Any, Awaitable, Callable
from urllib.parse import quote
from xml.sax.saxutils import escape

import httpx

from . import games
from .errors import FactoryError, InputError, NotConfiguredError

# /빌드설정 으로 바꿀 수 있는 값 (이름 → 설명)
SETTABLE = {
    "git_url": "깃 저장소 주소",
    "git_branch": "기본 브랜치",
    "git_credentials": "Jenkins 자격 증명 ID",
    "copy_to": "내 PC 복사 폴더",
    "exclude_paths": "빌드에서 뺄 폴더 (쉼표 구분)",
}
DEFAULTS: dict[str, Any] = {
    "jenkins_url": "http://127.0.0.1:8080",
    "job": "CatMergeTown-AOS",
    "start_script": "D:/Jenkins/start_jenkins.cmd",
    "jenkinsfile": "../Jenkins/Jenkinsfile.aos",
    "git_url": "https://github.com/nosoeugyub/CatMergeTown.git",
    "git_branch": "main",
    "git_credentials": "",
    "copy_to": "D:/Git/IdleRaising-/Builds/Android",
    "exclude_paths": "Assets/TEST",
    "unity_exe": "C:/Program Files/Unity/Hub/Editor/6000.3.30f1/Editor/Unity.exe",
    "name_prefix": "CatMergeTown",     # 결과 파일 이름 앞부분
    "build_method": "CatMergeTown.Editor.CatMergeTownBuild.BuildAndroid",
    "drive_game": "CatMergeTown",      # Drive 게임 폴더 이름
    "drive_folder": "빌드/AOS",         # 게임 폴더 안 업로드 위치 (비우면 Drive 업로드 안 함)
    "poll_sec": 15,
    "timeout_min": 180,
}


@dataclass
class BuildConfig:
    values: dict[str, Any]
    bot_root: Path
    data_dir: Path

    def __getattr__(self, k: str) -> Any:
        try:
            return self.values[k]
        except KeyError as e:
            raise AttributeError(k) from e

    @property
    def jenkinsfile_path(self) -> Path:
        p = Path(self.values["jenkinsfile"])
        return p if p.is_absolute() else (self.bot_root / p).resolve()


def _overrides_path(data_dir: Path, game: str = "") -> Path:
    """/빌드설정 저장 파일. 기본 게임은 build.json, 다른 게임은 build_<게임>.json."""
    return data_dir / (f"build_{game}.json" if game else "build.json")


def _override_game(ai_cfg: dict[str, Any]) -> str:
    return "" if ai_cfg.get("game") in (None, games.default(ai_cfg)) else ai_cfg["game"]


def load_config(ai_cfg: dict[str, Any], bot_root: Path, data_dir: Path) -> BuildConfig:
    v = dict(DEFAULTS)
    v.update({k: x for k, x in (ai_cfg.get("build") or {}).items() if x is not None})
    p = _overrides_path(data_dir, _override_game(ai_cfg))
    if p.exists():
        v.update(json.loads(p.read_text(encoding="utf-8")))
    return BuildConfig(v, bot_root, data_dir)


def save_overrides(ai_cfg: dict[str, Any], data_dir: Path, changes: dict[str, str]) -> dict[str, Any]:
    p = _overrides_path(data_dir, _override_game(ai_cfg))
    cur = json.loads(p.read_text(encoding="utf-8")) if p.exists() else {}
    for k, x in changes.items():
        if k not in SETTABLE:
            raise InputError(f"바꿀 수 없는 설정: {k}")
        cur[k] = x.strip()
    p.write_text(json.dumps(cur, ensure_ascii=False, indent=2), encoding="utf-8")
    return cur


def settings_text(cfg: BuildConfig) -> str:
    rows = [f"- {SETTABLE[k]} (`{k}`): `{cfg.values.get(k) or '(없음)'}`" for k in SETTABLE]
    return (f"🏗️ **빌드 설정** — Jenkins `{cfg.jenkins_url}` 작업 `{cfg.job}`\n" + "\n".join(rows)
            + f"\n- 인증: {'설정됨' if _auth() else '❌ .env 의 JENKINS_USER / JENKINS_API_TOKEN 비어 있음'}")


def _auth() -> tuple[str, str] | None:
    u, t = os.getenv("JENKINS_USER", "").strip(), os.getenv("JENKINS_API_TOKEN", "").strip()
    return (u, t) if u and t else None


def _client(cfg: BuildConfig) -> httpx.AsyncClient:
    auth = _auth()
    if not auth:
        raise NotConfiguredError("Jenkins 인증 정보가 없습니다.",
                                 "Jenkins 에서 API 토큰을 만들고 `.env` 에 JENKINS_USER / JENKINS_API_TOKEN 을 넣은 뒤 봇을 다시 켜세요.")
    return httpx.AsyncClient(base_url=cfg.jenkins_url.rstrip("/"), auth=auth, timeout=30, follow_redirects=False)


def _job_path(cfg: BuildConfig) -> str:
    return f"/job/{quote(cfg.job)}"


async def is_up(cfg: BuildConfig) -> bool:
    try:
        async with httpx.AsyncClient(timeout=5) as c:
            r = await c.get(cfg.jenkins_url.rstrip("/") + "/login")
            return r.status_code < 500
    except httpx.HTTPError:
        return False


def _launch(script: Path) -> None:
    """창 없이, 이 프로그램과 떼어서 켠다 — 창을 닫거나 Ctrl+C·콘솔 종료에 빌드 중인 Jenkins 가 같이 꺼지지 않게."""
    ps = ("$si = New-CimInstance -ClassName Win32_ProcessStartup -ClientOnly -Property @{ShowWindow=[uint16]0}; "
          "$r = Invoke-CimMethod Win32_Process -MethodName Create -Arguments @{CommandLine=('cmd.exe /c \"' + $env:CMT_START + '\"'); "
          "CurrentDirectory=$env:CMT_DIR; ProcessStartupInformation=$si}; exit $r.ReturnValue")
    r = subprocess.run(["powershell", "-NoProfile", "-NonInteractive", "-Command", ps], capture_output=True, timeout=60,
                       env={**os.environ, "CMT_START": str(script).replace("/", "\\"), "CMT_DIR": str(script.parent).replace("/", "\\")},
                       creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0))
    if r.returncode != 0:
        raise FactoryError("Jenkins 를 켜지 못했습니다.", f"`{script}` 를 직접 실행하세요.")


async def _get_patiently(c: httpx.AsyncClient, path: str, wait_sec: float = 300, every: float = 5) -> httpx.Response:
    """Jenkins 가 다시 켜지는 동안 끊겨도 기다린다 (진행 중이던 빌드는 재시작 뒤 이어진다)."""
    end = time.monotonic() + wait_sec
    while True:
        try:
            r = await c.get(path)
            if r.status_code < 500:
                return r
        except httpx.TransportError:
            if time.monotonic() > end:
                raise
        if time.monotonic() > end:
            return r
        await asyncio.sleep(every)


async def ensure_running(cfg: BuildConfig, wait_sec: int = 240) -> bool:
    """꺼져 있으면 start_jenkins.cmd 로 켠다. 켜졌으면 False(이미 켜짐)/True(방금 켬)."""
    if await is_up(cfg):
        return False
    script = Path(cfg.start_script)
    if not script.exists():
        raise NotConfiguredError("Jenkins 가 꺼져 있고 실행 스크립트도 없습니다.",
                                 "`Tools/Jenkins/setup_jenkins.ps1` 을 먼저 실행해 Jenkins 를 설치하세요.")
    await asyncio.to_thread(_launch, script)
    end = time.monotonic() + wait_sec
    while time.monotonic() < end:
        await asyncio.sleep(5)
        if await is_up(cfg):
            await asyncio.sleep(10)  # 플러그인 로딩 여유
            return True
    raise FactoryError("Jenkins 를 켰지만 응답이 없습니다.", f"`{script.parent / 'jenkins.log'}` 를 확인하세요.")


def _param_defaults(cfg: BuildConfig) -> dict[str, str]:
    return {
        "GIT_URL": cfg.git_url, "GIT_BRANCH": cfg.git_branch, "GIT_CREDENTIALS": cfg.git_credentials or "",
        "FLAVOR": "dev", "FORMAT": "apk", "UNITY_EXE": str(cfg.unity_exe).replace("/", "\\"),
        "COPY_TO": str(cfg.copy_to or "").replace("/", "\\"), "REQUESTED_BY": "",
        "EXCLUDE_PATHS": cfg.exclude_paths or "", "NAME_PREFIX": cfg.name_prefix, "BUILD_METHOD": cfg.build_method,
    }


def job_xml(cfg: BuildConfig) -> str:
    script = cfg.jenkinsfile_path.read_text(encoding="utf-8")
    # 첫 실행 전에도 매개변수 빌드가 되도록 작업 정의에 매개변수를 넣는다 (Jenkins 화면에서 기본값을 바꿀 수 있음)
    params = "".join(
        f"<hudson.model.StringParameterDefinition><name>{k}</name><defaultValue>{escape(v)}</defaultValue>"
        f"<trim>true</trim></hudson.model.StringParameterDefinition>"
        for k, v in _param_defaults(cfg).items())
    return f"""<?xml version='1.1' encoding='UTF-8'?>
<flow-definition plugin="workflow-job">
  <description>{escape(cfg.name_prefix)} AOS 빌드 (게임공장 봇이 관리 — 스크립트는 Tools/Jenkins/Jenkinsfile.aos)</description>
  <keepDependencies>false</keepDependencies>
  <properties><org.jenkinsci.plugins.workflow.job.properties.DisableConcurrentBuildsJobProperty/><jenkins.model.BuildDiscarderProperty><strategy class="hudson.tasks.LogRotator"><daysToKeep>-1</daysToKeep><numToKeep>30</numToKeep><artifactDaysToKeep>-1</artifactDaysToKeep><artifactNumToKeep>10</artifactNumToKeep></strategy></jenkins.model.BuildDiscarderProperty><hudson.model.ParametersDefinitionProperty><parameterDefinitions>{params}</parameterDefinitions></hudson.model.ParametersDefinitionProperty></properties>
  <definition class="org.jenkinsci.plugins.workflow.cps.CpsFlowDefinition" plugin="workflow-cps">
    <script>{escape(script)}</script>
    <sandbox>true</sandbox>
  </definition>
  <disabled>false</disabled>
</flow-definition>
"""


async def setup_job(cfg: BuildConfig) -> str:
    """Jenkins 작업을 만들거나 Jenkinsfile.aos 내용으로 갱신한다."""
    await ensure_running(cfg)
    xml = job_xml(cfg).encode("utf-8")
    headers = {"Content-Type": "application/xml; charset=utf-8"}
    async with _client(cfg) as c:
        r = await c.get(_job_path(cfg) + "/api/json")
        if r.status_code == 404:
            r = await c.post("/createItem", params={"name": cfg.job}, content=xml, headers=headers)
            action = "생성"
        else:
            r.raise_for_status()
            r = await c.post(_job_path(cfg) + "/config.xml", content=xml, headers=headers)
            action = "갱신"
        if r.status_code >= 400:
            raise FactoryError(f"Jenkins 작업 {action} 실패 (HTTP {r.status_code})", r.text[:300])
    return f"Jenkins 작업 `{cfg.job}` {action} 완료 — {cfg.jenkins_url}{_job_path(cfg)}"


@dataclass
class BuildResult:
    number: int = 0
    url: str = ""
    result: str = ""          # SUCCESS / FAILURE / ABORTED ...
    duration_sec: int = 0
    artifacts: list[str] = field(default_factory=list)
    log_tail: str = ""
    params: dict[str, str] = field(default_factory=dict)

    @property
    def ok(self) -> bool:
        return self.result == "SUCCESS"


async def run_build(cfg: BuildConfig, *, branch: str = "", flavor: str = "dev", fmt: str = "apk", by: str = "",
                    on_started: Callable[[BuildResult], Awaitable[None]] | None = None) -> BuildResult:
    await ensure_running(cfg)
    params = {
        "GIT_URL": cfg.git_url, "GIT_BRANCH": branch or cfg.git_branch, "GIT_CREDENTIALS": cfg.git_credentials or "",
        "FLAVOR": flavor, "FORMAT": fmt, "UNITY_EXE": str(cfg.unity_exe).replace("/", "\\"),
        "COPY_TO": str(cfg.copy_to or "").replace("/", "\\"), "REQUESTED_BY": by,
        "EXCLUDE_PATHS": cfg.exclude_paths or "", "NAME_PREFIX": cfg.name_prefix, "BUILD_METHOD": cfg.build_method,
    }
    res = BuildResult(params=params)
    async with _client(cfg) as c:
        r = await c.get(_job_path(cfg) + "/api/json")
        if r.status_code == 404:
            raise NotConfiguredError(f"Jenkins 에 `{cfg.job}` 작업이 없습니다.", "봇 폴더에서 `python -m factory_bot jenkins-setup` 을 실행하세요.")
        r = await c.post(_job_path(cfg) + "/buildWithParameters", data=params)
        if r.status_code not in (200, 201, 302):
            raise FactoryError(f"Jenkins 빌드 요청 실패 (HTTP {r.status_code})", r.text[:300])
        queue = r.headers.get("Location", "").rstrip("/")
        # 대기열 → 빌드 번호
        deadline = time.monotonic() + 3600
        while not res.number:
            if time.monotonic() > deadline:
                raise FactoryError("Jenkins 대기열에서 1시간 넘게 시작되지 않았습니다.")
            await asyncio.sleep(3)
            q = (await c.get(queue.replace(cfg.jenkins_url.rstrip("/"), "") + "/api/json")).json()
            if q.get("cancelled"):
                raise FactoryError("Jenkins 대기열에서 빌드가 취소되었습니다.")
            if q.get("executable"):
                res.number = int(q["executable"]["number"])
                res.url = q["executable"].get("url") or f"{cfg.jenkins_url}{_job_path(cfg)}/{res.number}/"
        if on_started:
            await on_started(res)
        # 끝날 때까지
        deadline = time.monotonic() + int(cfg.timeout_min) * 60 + 600
        while True:
            await asyncio.sleep(int(cfg.poll_sec))
            b = (await _get_patiently(c, f"{_job_path(cfg)}/{res.number}/api/json")).json()
            if not b.get("building") and b.get("result"):
                res.result = b["result"]
                res.duration_sec = int(b.get("duration", 0) / 1000)
                res.artifacts = [a["relativePath"] for a in b.get("artifacts", []) if not a["relativePath"].endswith(".log")]
                break
            if time.monotonic() > deadline:
                res.result = "TIMEOUT"
                break
        if not res.ok:
            t = await c.get(f"{_job_path(cfg)}/{res.number}/consoleText")
            lines = [ln for ln in t.text.splitlines() if ln.strip()]
            res.log_tail = "\n".join(lines[-40:])
    return res


async def fetch_result(cfg: BuildConfig, number: int) -> BuildResult:
    """이미 끝난(또는 진행 중인) Jenkins 빌드의 결과를 읽는다 — 끝날 때까지 기다린다."""
    async with _client(cfg) as c:
        while True:
            b = (await c.get(f"{_job_path(cfg)}/{number}/api/json")).json()
            if not b.get("building") and b.get("result"):
                break
            await asyncio.sleep(int(cfg.poll_sec))
        params: dict[str, str] = {}
        for a in b.get("actions", []):
            for p in (a or {}).get("parameters", []) or []:
                params[p["name"]] = str(p.get("value", ""))
        r = BuildResult(number=number, url=b.get("url") or f"{cfg.jenkins_url}{_job_path(cfg)}/{number}/",
                        result=b["result"], duration_sec=int(b.get("duration", 0) / 1000),
                        artifacts=[a["relativePath"] for a in b.get("artifacts", []) if not a["relativePath"].endswith(".log")],
                        params={k: params.get(k, "") for k in ("GIT_URL", "GIT_BRANCH", "FLAVOR", "FORMAT", "COPY_TO", "REQUESTED_BY")})
        r.params["FLAVOR"] = r.params["FLAVOR"] or "dev"
        r.params["FORMAT"] = r.params["FORMAT"] or "apk"
        if not r.ok:
            t = await c.get(f"{_job_path(cfg)}/{number}/consoleText")
            r.log_tail = "\n".join([ln for ln in t.text.splitlines() if ln.strip()][-40:])
    return r


async def local_artifact(cfg: BuildConfig, r: BuildResult) -> Path | None:
    """빌드 결과 파일의 로컬 경로 — 내 PC 복사 폴더에 있으면 그걸, 없으면 Jenkins 에서 내려받는다."""
    if not r.artifacts:
        return None
    rel = r.artifacts[0]
    name = Path(rel).name
    if r.params.get("COPY_TO"):
        p = Path(r.params["COPY_TO"]) / name
        if p.exists():
            return p
    out = cfg.data_dir / "builds" / name
    out.parent.mkdir(parents=True, exist_ok=True)
    async with _client(cfg) as c:
        async with c.stream("GET", f"{_job_path(cfg)}/{r.number}/artifact/{quote(rel)}", timeout=None) as resp:
            resp.raise_for_status()
            with out.open("wb") as f:
                async for chunk in resp.aiter_bytes(1 << 20):
                    f.write(chunk)
    return out


def report(cfg: BuildConfig, r: BuildResult, drive_link: str = "", drive_note: str = "") -> str:
    p = r.params
    head = (f"브랜치 `{p['GIT_BRANCH']}` · {'개발·QA' if p['FLAVOR'] == 'dev' else '출시'} · {p['FORMAT'].upper()} "
            f"· [Jenkins #{r.number}]({r.url})")
    if r.ok:
        names = [Path(a).name for a in r.artifacts]
        lines = [f"✅ **AOS 빌드 완료** ({r.duration_sec // 60}분 {r.duration_sec % 60}초) — {head}"]
        if drive_link:
            lines.append(f"📁 **Google Drive**: {drive_link}")
        elif drive_note:
            lines.append(drive_note)
        for n in names:
            lines.append(f"- 📦 `{n}` — [받기]({r.url}artifact/Builds/Android/{quote(n)})"
                         + (f" · 내 PC: `{p['COPY_TO']}\\{n}`" if p["COPY_TO"] else ""))
        lines.append("폰 설치: APK 를 폰으로 옮겨 열기 (출처를 알 수 없는 앱 허용 필요)")
        return "\n".join(lines)
    return (f"❌ **AOS 빌드 실패** ({r.result}) — {head}\n"
            f"```\n{r.log_tail[-1500:]}\n```\n전체 로그: {r.url}console · Unity 로그: {r.url}artifact/unity_build.log")
