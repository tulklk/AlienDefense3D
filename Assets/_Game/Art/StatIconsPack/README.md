# Galactic Defense Stat Icons Pack

25 stat motifs in two variants, 50 separate RGBA PNGs, 256 x 256. No embedded labels or values. Extracted from two generated 5 x 5 sheets, cleaned and centered; not native individually rendered 256px originals.

## Unity
Import StatIcons and StatTiles into Assets/_Game/Art/GalacticDefense/StatIconsPack/. Keep Reference outside Assets if not needed. Texture Type: Sprite (2D and UI); Sprite Mode: Single; PPU: 100; Alpha Is Transparency: enabled; Mip Maps: off; Wrap: Clamp; Filter: Bilinear; Max Size: 256. Verify Android compression quality. Use preserve aspect and neutral white tint.

Prefer standalone icons inside existing Core Stats and Full Stats cards; tile variants are optional standalone UI cells, not an extra background for already framed cards. Use actual stat IDs in the existing resolver and preserve existing formulas, values and costs. Blast is a generic explosion motif and may be used for Omega Blast only if appropriate. DOTDamage and Burn use similar flame motifs. LargestCrowd is a targeting icon; use existing assets for other target modes. Keep existing Mastery and Lock icons from the main Defense pack. Verify art in Unity; no runtime or device tests were performed.
