using System;
using CatMergeTown.Data;
using CatMergeTown.Hud;
using UnityEditor;
using UnityEngine;

namespace CatMergeTown.Editor
{
    /// <summary>
    /// T-091 시안용: 보드 크기·화면 배치 시안을 에셋에 적용한다 (성엽님이 캡처를 보고 고른다).
    /// 배치 실행: Unity.exe -batchmode -projectPath . -executeMethod CatMergeTown.Editor.CatMergeTownBoardSizeVariants.ApplyAndCapture
    ///   환경 변수 CMT_BOARD_VARIANT = A | B | C. 적용 후 T-048 캡처 도구로 4가지 비율을 찍는다.
    /// 값은 안전 영역 높이 비율(아래 → 위): 하단 바 | 보드 | 주문 | 마을 대표 장소 | 상단 HUD.
    /// </summary>
    public static class CatMergeTownBoardSizeVariants
    {
        public struct Variant
        {
            public string Id; public int Rows; public float Bottom, BoardTop, OrdersTop, RestoreTop;
        }

        // 1080×1920 기준: 가로 7칸을 화면 폭에 꽉 채우면 칸 = 1080/7 ≈ 154px = 화면 높이의 8.04%.
        public static readonly Variant[] Variants =
        {
            // A: 7×7 그대로, 보드를 화면 폭에 꽉 (16:9 에서 보드 56%)
            new Variant { Id = "A", Rows = 7, Bottom = 0.07f, BoardTop = 0.633f, OrdersTop = 0.79f, RestoreTop = 0.952f },
            // B: 7×8 (16:9 에서 보드 64%)
            new Variant { Id = "B", Rows = 8, Bottom = 0.07f, BoardTop = 0.713f, OrdersTop = 0.86f, RestoreTop = 0.952f },
            // C: 7×9 레퍼런스 게임 크기 (16:9 에서 보드 약 70%, 마을 대표 장소는 주문 뒤 배경으로만)
            new Variant { Id = "C", Rows = 9, Bottom = 0.06f, BoardTop = 0.77f, OrdersTop = 0.948f, RestoreTop = 0.952f },
        };

        public static void ApplyAndCapture()
        {
            var id = (Environment.GetEnvironmentVariable("CMT_BOARD_VARIANT") ?? "A").Trim().ToUpperInvariant();
            var v = Array.Find(Variants, x => x.Id == id);
            if (v.Id == null) { Debug.LogError("[CatMergeTown] T-091 시안: 알 수 없는 시안 " + id); EditorApplication.Exit(1); return; }
            Apply(v);
            CatMergeTownBoardAspectCapture.RunBatch();
        }

        public static void Apply(Variant v)
        {
            var cfg = AssetDatabase.LoadAssetAtPath<GameConfig>(CatMergeTownSceneBuilder.Root + "/Data/GameConfig.asset");
            var so = new SerializedObject(cfg);
            so.FindProperty("boardHeight").intValue = v.Rows;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(cfg);

            var lay = AssetDatabase.LoadAssetAtPath<BoardScreenLayoutConfig>(CatMergeTownSceneBuilder.Root + "/Data/BoardScreenLayoutConfig.asset");
            var lo = new SerializedObject(lay);
            lo.FindProperty("inventoryAtBottom").boolValue = true;
            lo.FindProperty("inventoryHeight").floatValue = v.Bottom;
            lo.FindProperty("boardTop").floatValue = v.BoardTop;
            lo.FindProperty("ordersTop").floatValue = v.OrdersTop;
            lo.FindProperty("restoreTop").floatValue = v.RestoreTop;
            lo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(lay);
            AssetDatabase.SaveAssets();
            Debug.Log($"[CatMergeTown] T-091 시안 {v.Id} 적용: 7×{v.Rows}, 하단 {v.Bottom} 보드~{v.BoardTop} 주문~{v.OrdersTop} 장소~{v.RestoreTop}");
        }
    }
}
