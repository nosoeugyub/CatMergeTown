using System.Collections.Generic;
using System.Reflection;
using CatMergeTown.Data;
using CatMergeTown.Dialogue;
using CatMergeTown.Hud;
using CatMergeTown.Opening;
using CatMergeTown.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// T-093 인트로 캐릭터 반신 표시 완료 기준.
    /// 1) 인트로 캐릭터의 반신 크기·세로 잘림 비율이 주문 카드 손님 초상과 같은 값(HalfBodyPortrait)이다.
    /// 2) 인트로를 처음부터 끝까지 재생하는 동안 컷마다 보이는 캐릭터는 허리 위만 보이고 발끝(그림 아래 끝)은 자르기 영역 밖이다.
    /// 3) 주문 패널·대사 창은 예전 값(560 / 300) 그대로다.
    /// </summary>
    public class HalfBodyPortraitTests
    {
        private const float Px = 0.01f;
        private readonly List<Object> _cleanup = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _cleanup) if (o != null) Object.DestroyImmediate(o);
            _cleanup.Clear();
        }

        // ───────── 도우미 ─────────

        private Sprite NewSprite(string name)
        {
            var tex = new Texture2D(4, 4);
            _cleanup.Add(tex);
            var s = Sprite.Create(tex, new Rect(0, 0, 4, 4), Vector2.one * 0.5f);
            s.name = name;
            _cleanup.Add(s);
            return s;
        }

        private CharacterSpriteSet NewSet()
        {
            var set = ScriptableObject.CreateInstance<CharacterSpriteSet>();
            _cleanup.Add(set);
            var moka = new CharacterSpriteSet.Entry { characterId = OpeningScript.MokaId, displayName = "모카" };
            foreach (CharacterExpression e in System.Enum.GetValues(typeof(CharacterExpression)))
                moka.Set(e, NewSprite("PC01_" + e));
            set.characters.Add(moka);
            set.characters.Add(new CharacterSpriteSet.Entry
            {
                characterId = OpeningScript.BoriId, displayName = "보리", normal = NewSprite("N01_기본"), smile = NewSprite("N01_웃음"),
            });
            return set;
        }

        private OpeningView NewOpening(List<OpeningScript.Page> pages, CharacterSpriteSet set)
        {
            var script = ScriptableObject.CreateInstance<OpeningScript>();
            _cleanup.Add(script);
            script.pages = pages;
            script.characters = set;
            script.characterMotion = new CharacterMotionSettings();
            var go = new GameObject("Opening", typeof(RectTransform));
            _cleanup.Add(go);
            ((RectTransform)go.transform).sizeDelta = new Vector2(1080f, 1920f);
            var view = go.AddComponent<OpeningView>();
            view.Script = script;
            var config = ScriptableObject.CreateInstance<GameConfig>();
            _cleanup.Add(config);
            config.openingMaxSec = 30f;
            config.openingSkippable = true;
            view.Config = config;
            return view;
        }

        /// <summary>자르기 영역 안에서 그림이 보이는 모습 (월드 좌표, 회전 없음).</summary>
        private struct Cut
        {
            public float ClipBottom, ClipTop, BodyBottom, BodyTop, ClipHeight, BodyHeight;
            /// <summary>그림 키 중 자르기 영역 안에 들어온 비율.</summary>
            public float VisibleRatio => (Mathf.Min(ClipTop, BodyTop) - Mathf.Max(ClipBottom, BodyBottom)) / (BodyTop - BodyBottom);
        }

        private static Cut Measure(RectTransform clip, RectTransform body)
        {
            var c = new Vector3[4];
            var b = new Vector3[4];
            clip.GetWorldCorners(c);
            body.GetWorldCorners(b);
            return new Cut
            {
                ClipBottom = c[0].y, ClipTop = c[1].y, BodyBottom = b[0].y, BodyTop = b[1].y,
                ClipHeight = clip.rect.height, BodyHeight = body.rect.height,
            };
        }

        /// <summary>주문 카드 하나를 만들고 손님 초상(자르기 영역·그림)을 돌려준다.</summary>
        private (RectTransform clip, RectTransform body) NewOrderCardPortrait()
        {
            var go = new GameObject("OrderPanel", typeof(RectTransform));
            _cleanup.Add(go);
            ((RectTransform)go.transform).sizeDelta = new Vector2(1000f, 400f);
            var panel = go.AddComponent<OrderPanelView>();
            typeof(OrderPanelView).GetMethod("EnsureCards", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(panel, new object[] { 1 });
            var body = (RectTransform)panel.Cards[0].Portrait.transform;
            return ((RectTransform)body.parent, body);
        }

        // ───────── 1) 같은 값 ─────────

        [Test]
        public void SharedRule_SameValuesAsOrderPanel_AndDialogue()
        {
            Assert.AreEqual(560f, HalfBodyPortrait.Size, "대사 창·인트로 크기");
            Assert.AreEqual(300f, HalfBodyPortrait.Visible, "대사 창·인트로 보이는 높이");
            Assert.AreEqual(HalfBodyPortrait.VisibleRatio, OrderPanelView.PortraitVisible / OrderPanelView.PortraitSize, 1e-6f, "주문 손님도 같은 잘림 비율");
            Assert.AreEqual(HalfBodyPortrait.Visible / HalfBodyPortrait.Size, HalfBodyPortrait.VisibleRatio, 1e-6f);

            // 대사 창 기본값도 같은 규칙
            var go = new GameObject("Dialogue", typeof(RectTransform));
            _cleanup.Add(go);
            var dlg = go.AddComponent<NpcDialogueView>();
            var f = BindingFlags.Instance | BindingFlags.NonPublic;
            Assert.AreEqual(HalfBodyPortrait.Size, (float)typeof(NpcDialogueView).GetField("portraitSize", f).GetValue(dlg));
            Assert.AreEqual(HalfBodyPortrait.Visible, (float)typeof(NpcDialogueView).GetField("portraitVisible", f).GetValue(dlg));
        }

        [Test]
        public void OrderCardPortrait_SmallerThanDialogue_SameCutRatio()
        {
            var (clip, body) = NewOrderCardPortrait();
            Assert.IsNotNull(clip.GetComponent<RectMask2D>(), "주문 카드 초상 자르기 영역");
            var m = Measure(clip, body);
            Assert.AreEqual(300f * OrderPanelView.PortraitScale, m.ClipHeight, Px);
            Assert.AreEqual(560f * OrderPanelView.PortraitScale, m.BodyHeight, Px);
            Assert.AreEqual(300f / 560f, m.VisibleRatio, 1e-4f);
            Assert.Less(m.BodyBottom, m.ClipBottom, "허리 아래는 판 윗변 아래");
            // 12-02: 손님 머리가 위 HUD 에 잘리지 않는다 — 주문 영역(300) + 마을 장소 최소 높이(160) 안에 들어온다
            var layout = UnityEditor.AssetDatabase.LoadAssetAtPath<BoardScreenLayoutConfig>("Assets/CatMergeTown/Data/BoardScreenLayoutConfig.asset");
            Assert.LessOrEqual(OrderPanelView.PlateTop + OrderPanelView.PortraitVisible + 6f, layout.ordersHeight + layout.restoreMinHeight, "가장 짧은 화면에서도 HUD 아래");
        }

        // ───────── 2) 인트로 캐릭터 = 주문 카드 손님과 같은 크기·잘림 ─────────

        [Test]
        public void OpeningCast_SameSizeAndCutRatio_AsOrderCardPortrait()
        {
            var (orderClip, orderBody) = NewOrderCardPortrait();
            var order = Measure(orderClip, orderBody);

            var view = NewOpening(OpeningScript.DefaultPages(), NewSet());
            view.Play();
            view.Tick(15f); // 컷 4: 모카(대기)·보리(말함)
            foreach (var id in new[] { OpeningScript.MokaId, OpeningScript.BoriId })
            {
                var clip = view.CharacterRectOf(id);
                var body = view.CharacterBodyRectOf(id);
                Assert.IsNotNull(clip, id);
                Assert.IsNotNull(clip.GetComponent<RectMask2D>(), id + ": 반신 자르기 영역");
                Assert.AreEqual(HalfBodyPortrait.Visible, clip.rect.height, Px, id + ": 보이는 높이 = 대사 창");
                Assert.AreEqual(HalfBodyPortrait.Size, body.rect.height, Px, id + ": 그림 크기 = 대사 창");
                Assert.AreEqual(HalfBodyPortrait.Size, body.rect.width, Px, id + ": 그림 너비 = 대사 창");
            }

            // 움직임(숨쉬기·통통)이 없는 기본 자세의 잘림 비율이 주문 카드와 같다
            var rest = new GameObject("Rest", typeof(RectTransform));
            _cleanup.Add(rest);
            var restClip = (RectTransform)rest.transform;
            HalfBodyPortrait.PlaceClipAt(restClip, new Vector2(0.5f, 0.26f));
            var restBody = (RectTransform)new GameObject("Body", typeof(RectTransform)).transform;
            restBody.SetParent(restClip, false);
            HalfBodyPortrait.PlaceInClipWaistPivot(restBody, Vector2.zero);
            Assert.AreEqual(order.VisibleRatio, Measure(restClip, restBody).VisibleRatio, 1e-4f, "인트로 기본 자세 잘림 비율 = 주문 카드");
        }

        [Test]
        public void OpeningCast_EveryFrame_WaistUpOnly_FeetHidden()
        {
            var view = NewOpening(OpeningScript.DefaultPages(), NewSet());
            view.Play();
            var motion = view.CharacterMotion;
            // 허리 위보다 더 보이는 것은 통통(위로 튀기)만큼뿐 (Pop 으로 작아진 그림 기준). 숨쉬기·Pop 으로 커지면 머리 위가 조금 잘려 덜 보인다.
            float upper = HalfBodyPortrait.VisibleRatio
                + motion.talkBounceHeight / (HalfBodyPortrait.Size * Mathf.Min(1f, motion.popFromScale)) + 0.01f;
            const float lower = 0.4f;
            var seenCuts = new HashSet<int>();
            int checkedFrames = 0;
            for (int step = 0; step < 200 && view.IsPlaying; step++)
            {
                foreach (var pose in view.CurrentCast)
                {
                    var clip = view.CharacterRectOf(pose.CharacterId);
                    var body = view.CharacterBodyRectOf(pose.CharacterId);
                    Assert.IsNotNull(clip.GetComponent<RectMask2D>());
                    var m = Measure(clip, body);
                    string at = $"컷 {view.Player.PageIndex + 1} {view.Player.Elapsed:0.00}초 {pose.CharacterId}";
                    Assert.Less(m.BodyBottom, m.ClipBottom - 1f, at + ": 발끝이 잘림선 아래 (안 보임)");
                    Assert.LessOrEqual(m.VisibleRatio, upper, at + ": 허리 위만 보임 (허리 아래가 보이지 않음)");
                    Assert.GreaterOrEqual(m.VisibleRatio, lower, at + ": 상반신이 보임");
                    Assert.AreEqual(view.CharacterMotion.areaMin.y, clip.anchorMin.y, 1e-6f, at + ": 잘림선 = 대사 상자 위 끝");
                    seenCuts.Add(view.Player.PageIndex);
                    checkedFrames++;
                }
                view.Tick(0.15f);
            }
            Assert.Greater(checkedFrames, 0);
            Assert.GreaterOrEqual(seenCuts.Count, 2, "캐릭터가 나오는 컷(3·4)을 모두 확인");
        }

        [Test]
        public void OpeningSingleStanding_WithoutCast_IsAlsoHalfBody()
        {
            var basic = NewSprite("N01_기본");
            var pages = new List<OpeningScript.Page>
            {
                new OpeningScript.Page
                {
                    duration = 4f,
                    lines = new List<OpeningScript.Line>
                    {
                        new OpeningScript.Line { speaker = "보리", text = "안녕", portrait = basic },
                    },
                },
            };
            var view = NewOpening(pages, NewSet());
            view.Play();
            view.Tick(1f);
            Assert.AreSame(basic, view.CurrentPortrait);
            var clip = view.CurrentPortraitClipRect;
            var body = view.CurrentPortraitBodyRect;
            Assert.IsNotNull(clip);
            Assert.IsNotNull(clip.GetComponent<RectMask2D>());
            var m = Measure(clip, body);
            Assert.AreEqual(HalfBodyPortrait.Visible, m.ClipHeight, Px);
            Assert.AreEqual(HalfBodyPortrait.Size, m.BodyHeight, Px);
            Assert.AreEqual(HalfBodyPortrait.VisibleRatio, m.VisibleRatio, 1e-4f);
            Assert.Less(m.BodyBottom, m.ClipBottom, "발끝 안 보임");
        }
    }
}
