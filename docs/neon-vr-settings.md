# Neon sign sort and blend settings for VR

These are the settings the plugin uses for the font signs. They keep one world mesh and one
material per word, with no per-eye copy and no per-eye offset.

## Sort order

| part | queue | why |
| --- | ---: | --- |
| wall and gate glass | 3000 | transparent glass draws after the room |
| bright word layer | 3001 | draws after the dim base, 12 mm in front |
| soft texture halo | 2997 | draws before the glass, so it does not wash out the letters |
| depth copy | 2998 | draws just before the glass |
| floor and wall reflection | 2900 | under everything else |
| channel rails and tabs | 2000 | opaque hardware draws before the glass |

Within one neon mesh the shell triangles come before the core triangles. The shell is
semi-transparent. The core is bright and nearly opaque. The core is drawn after the shell,
so it reads as the lit centre.

## Blend and depth

- Shell: alpha blend, `SrcAlpha OneMinusSrcAlpha`, `ZWrite Off`, `ZTest LEqual`, `Cull Off`.
- Core: alpha blend, `SrcAlpha OneMinusSrcAlpha`, `ZWrite Off`, `ZTest LEqual`, `Cull Off`.
- Channel halo quads: alpha blend, `ZWrite Off`, `ZTest LEqual`.
- Channel rails, tabs and back plate: alpha blend with alpha 1, `ZTest LEqual`.
- The material colour is multiplied by the vertex colour. The shell carries the soft glow
  in its vertex alpha. The core uses white vertex colour.
- The material colour follows the room light a few times a second. Values above 1 are
  allowed so the game's bloom can pick up the core.

## No flicker

- Do not write depth for the transparent glass or the halo.
- Keep the shell and core on separate geometry. The core radius is 0.60 of the shell radius
  and its centre moves 0.22 of the shell radius toward the viewer. No face is shared.
- Keep one material for the whole word. Do not add a second full mesh for the glow.
- Keep the piece transform in world space. Do not parent signs to a camera or change them
  per eye.
- Use the same queue for both eyes. Single-pass instanced stereo draws the one world mesh
  once for both eyes.
- Do not use additive blending on the shell or core. Additive glass over a bright scene
  washes out the core and shows sorting flicker when two words overlap.

The built-in shaders are chosen in this order: `Sprites/Default`, `Particles/Standard Unlit`,
`Unlit/Transparent`, then `Legacy Shaders/Particles/Alpha Blended`. The plugin sets the
render queue and the colour. The built-in shaders already use alpha blend, no depth write
and `ZTest LEqual`.
