# NPC animation resource repair (2026-12-29)

Base: main 5709beda. Original character portraits untouched (166 PNG); all existing animation PNG paths and .meta/GUIDs preserved.

- Walking: regenerated 328 frames for 41 animated NPCs. Continuous inverse displacement on original premultiplied RGBA; no rectangular leg cutouts, leg-top pixel stretching, fixed leg layer compositing, or regenerated outline. Foot motion is restrained to prevent silhouette collapse.
- Idle/action: regenerated 48 frames for N03 (hammer/pocket), N06 (ears and hand), N08 (staff), N34 (glass/tail); localized motion amplitudes and feathered influence reduced; original poses and 12-frame timing maintained.
- Lobby: facing direction mirrors the full silhouette instead of compressing the X scale to 0.15 through a turn. Existing static breathing remains.
- QA: 45 clips / 376 regenerated frames, alpha silhouette validation 0 flagged; max area deviation reduced from 8.54% to 1.57%, maximum new foot displacement 6 pixels. All 41 walking contact sheets and priority before/after examples reviewed. This is not proof of phone rendering: verify live gait and device performance separately.
- Run validator against proposed folders before copying: python Tools/Art/validate_animation_fix.py WALK_DIR IDLE_DIR REPORT_CSV.
- Existing sprite imports, complete sequence counts and no-width-squash tests included. Scene setup and release policy not touched.
