# #149 stage 6, the drawing canvas: three choices and a confirmation (2026-12-18)

This page put stage 6 of #149 to the owner, after stage 5's independent critique said READY (#149 issuecomment-7834499609). The questions:
1. Light concrete (#672): the 3.10 margin, #938E81 (recommended), or keep #969083.
2. Dark concrete: recess the area to #191917 (recommended), or lift it to #3F3F3D.
3. The 'partly hidden' line: ISO 128-2 type 05 phantom (recommended), or dash-dot.
4. The canvas as drawn: approve and build C1 to C4 (recommended), or changes first.

The owner's answers, 2026-12-18, recorded word for word on #149 issuecomment-7834551849:
1. «هامش 3.10 (مُوصى به)»
2. «تغميق المساحة (مُوصى به)»
3. «خط الشبح ISO (مُوصى به)»
4. «اعتماد وبدء البناء (مُوصى به)»

- C1 (#789) carries the phantom line.
- C2 (#819) carries the palette values.
- Oxygen's gap row for those values is muhammadbayoumi/oxygen#128.

The page is the artifact "#149 · Stage 6: the drawing canvas, three choices and a confirmation", https://claude.ai/artifact/Jtei7SP1iyYJomTDmJ9Mjm. Its `index.html` (about 11 MB of embedded renders) is not committed. Rebuild it from the files here.

**Rebuilding it:**

    python -I build.py --mock <a worktree of claude/canvas-149-stage4-mock-3 at fb679b9> --pics <the render folder> --out index.html > question.json

- **The model:** every number on the page is computed from the mock's palettes and renderer, and asserted by the builder.
- **The pictures:** sheets 12b, 20 and 21 of `mbi.gallery --render` on the mock branch, which never merges.
- **`overlap.js`** is the `mbi-ask` skill's layout check, inlined into the page. It reported clean.
