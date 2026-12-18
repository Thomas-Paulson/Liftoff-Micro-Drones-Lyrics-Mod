// Liftoff Lyrics custom TMP SDF shader.
//
// The reference values below come from the Lyrical reference files in this workspace:
//   plugin/shaders/lyrics.hlsl
//   plugin/wshader.lua
//   plugin/screen.lua
// Each number is copied from the source line named beside it. The shader uses only the
// font atlas (the TMP SDF texture): no other texture and no new art.
//
// The bundle builder in Assets/LiftoffLyrics/Editor/BuildShaderBundle.cs puts this one
// shader in LiftoffLyricsShaders.bundle under the name below. The mod loads that name.
Shader "Liftoff Lyrics/TMP SDF Custom"
{
    Properties
    {
        _MainTex ("Font Atlas", 2D) = "white" {}
        _FaceColor ("Face Color", Color) = (1,1,1,1)
        _OutlineColor ("Outline Color", Color) = (0,0,0,1)
        _OutlineWidth ("Outline Width", Range(0, 1)) = 0.18
        _GlowColor ("Glow Color", Color) = (1,1,1,1)
        _GlowOffset ("Glow Offset", Float) = 0
        _GlowInner ("Glow Inner", Range(0, 1)) = 0.0
        _GlowOuter ("Glow Outer", Float) = 1.4
        _GlowPower ("Glow Power", Float) = 4.45
        _GradientScale ("Gradient Scale", Float) = 10
        _ScaleRatioA ("Scale Ratio A", Float) = 1
        _TextureWidth ("Texture Width", Float) = 512
        _TextureHeight ("Texture Height", Float) = 512
        _GradColor0 ("Gradient Stop 0", Color) = (0.333,0.812,0.651,1)
        _GradColor1 ("Gradient Stop 1", Color) = (0.663,0.965,0.424,1)
        _GradColor2 ("Gradient Stop 2", Color) = (0.447,0.965,0.643,1)
        _GradColor3 ("Gradient Stop 3", Color) = (1,0.824,0.227,1)
        _GradStops ("Gradient Stops", Range(2, 4)) = 4
        _GradAngle ("Gradient Angle", Float) = 90
        _GradScale ("Gradient Scale", Float) = 0.04
        _GradScrollSpeed ("Scroll Speed", Float) = 0.08
        _BevelDepth ("Bevel Depth", Range(0, 0.5)) = 0.1
        _BevelColor ("Bevel Light Color", Color) = (1,1,1,1)
        [ToggleUI] _UseCustom ("Use Custom Effects", Float) = 1
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest LEqual
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "LIFTOFF_TMP_SDF"

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _FaceColor;
            fixed4 _OutlineColor;
            float _OutlineWidth;
            fixed4 _GlowColor;
            float _GlowOffset;
            float _GlowInner;
            float _GlowOuter;
            float _GlowPower;
            float _GradientScale;
            float _ScaleRatioA;
            float _TextureWidth;
            float _TextureHeight;
            fixed4 _GradColor0;
            fixed4 _GradColor1;
            fixed4 _GradColor2;
            fixed4 _GradColor3;
            float _GradStops;
            float _GradAngle;
            float _GradScale;
            float _GradScrollSpeed;
            float _BevelDepth;
            fixed4 _BevelColor;
            float _UseCustom;

            struct appdata_t
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
                float2 uv0 : TEXCOORD0;
                float2 uv2 : TEXCOORD1;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv0 : TEXCOORD0;
                float2 uv2 : TEXCOORD1;
                float3 local : TEXCOORD2;
            };

            v2f vert(appdata_t v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv0 = v.uv0;
                o.uv2 = v.uv2;
                o.local = v.vertex.xyz;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // TMP's signed distance: the atlas alpha of 0.5 is the glyph edge.
                float sd = tex2D(_MainTex, i.uv0).a - 0.5;
                float aa = max(fwidth(sd), 1e-5) * max(abs(_ScaleRatioA), 0.001);
                float face = smoothstep(-aa, aa, sd);

                // Outline: the same edge pushed out by _OutlineWidth SDF units.
                float outlineWidth = max(_OutlineWidth, 0.0) * max(_GradientScale, 0.001) * 0.18;
                float outlineEdge = smoothstep(-outlineWidth - aa, -outlineWidth + aa, sd);
                float outline = saturate(outlineEdge - face);

                // Four-stop gradient, per pixel. The reference interpolates four clamped stops
                // (wshader.lua:509-512, "grad_stops" clamped 1..4) and moves the gradient by
                // the 0.08 RGB flow factor (shaders/lyrics.hlsl:162).
                // Local text coordinates, not world: the gradient moves with the piece, so a
                // turned wall or a floor does not flatten it.
                float angle = radians(_GradAngle);
                float2 gradDir = float2(cos(angle), sin(angle));
                float coord = dot(i.local.xy, gradDir);
                float t = frac(coord * _GradScale + _Time.y * _GradScrollSpeed);
                float gx = saturate(t) * max(_GradStops - 1.0, 1.0);
                float3 grad = lerp(_GradColor0.rgb, _GradColor1.rgb, saturate(gx));
                grad = lerp(grad, _GradColor2.rgb, saturate(gx - 1.0));
                grad = lerp(grad, _GradColor3.rgb, saturate(gx - 2.0));

                // With the custom effects off, the bright layer gets a plain face colour:
                // no scrolling stops, no glow and no bevel.
                float3 faceFill = _UseCustom > 0.5 ? grad : float3(1.0, 1.0, 1.0);
                float3 rgb = lerp(_OutlineColor.rgb, faceFill, face);
                float alpha = max(face, outline);

                // Custom effects are a branch, so the bright material can set _UseCustom to 0
                // and get the plain face and outline with no scrolling, glow or bevel.
                if (_UseCustom > 0.5)
                {
                    // Outer glow: the reference light is
                    // 0.72 * (1-x)^p + 0.28 * (1-x)^(3p+2), with p = 1.3 + (falloff-1)*0.35
                    // (lyrics.hlsl:1162-1163; wshader.lua:517-518). The 10% falloff preset
                    // gives p = 4.45. The light is mixed with
                    // k = 0.55 / 14 * strength / 5 (wshader.lua:517-518); the Basic Paint
                    // preset uses strength 3 (screen.lua:66), so k = 0.55/14*3/5.
                    // TMP alpha is 0.5 at the glyph edge and 0 at the far edge of the SDF
                    // spread, so sd spans [-0.5, 0.5]. Map the full half-range to the
                    // reference reach (1.4 letter heights) before the falloff curve; using
                    // _GlowOuter directly in SDF units would stop at x = 0.5/1.4.
                    float sdfHalf = 0.5;
                    float reach = max(_GlowOuter, 1e-4);
                    float x = saturate((-sd / sdfHalf) * (1.4 / reach));
                    float p = max(_GlowPower, 1.0);
                    float light = 0.72 * pow(1.0 - x, p) + 0.28 * pow(1.0 - x, 3.0 * p + 2.0);
                    float k = 0.55 / 14.0 * 3.0 / 5.0;
                    float glow = (1.0 - pow(max(1.0 - k, 1e-4), 14.0 * light)) * _GlowColor.a;
                    glow *= saturate(1.0 - max(face, outline));

                    // Inner glow: soft light just inside the glyph edge. The reference keeps
                    // the inner glow inside the letter (lyrics.hlsl:1162-1163).
                    float inner = _GlowInner > 1e-4
                        ? saturate(1.0 - sd / _GlowInner) * face
                        : 0.0;
                    inner *= _GlowColor.a * 0.6;

                    // Bevel from a distance-field offset. The reference's depth is a share of
                    // the letter height (wshader.lua:265-268); 10 is the Jade preset
                    // (screen.lua:62). Here the offset is 1% of the texture per 0.1 depth, and
                    // the light comes from the upper left. This gives a lit near edge and a
                    // darker far edge without another texture.
                    float texel = _BevelDepth * 0.01;
                    float dx = tex2D(_MainTex, i.uv0 + float2(texel, 0)).a -
                               tex2D(_MainTex, i.uv0 - float2(texel, 0)).a;
                    float dy = tex2D(_MainTex, i.uv0 + float2(0, texel)).a -
                               tex2D(_MainTex, i.uv0 - float2(0, texel)).a;
                    float2 normal = normalize(float2(dx, dy) + 1e-5);
                    float lit = saturate(dot(normal, normalize(float2(-0.45, 0.89))));
                    float bevel = saturate(_BevelDepth * 8.0);
                    float3 bevelColor = rgb * (0.62 + 0.62 * lit) + _BevelColor.rgb * (0.12 * lit);
                    rgb = lerp(rgb, bevelColor, face * bevel);

                    // Compose the glow under the letter, so the face stays crisp.
                    rgb = lerp(rgb, _GlowColor.rgb, glow * (1.0 - alpha));
                    alpha = max(alpha, glow);
                    rgb = lerp(rgb, _GlowColor.rgb, inner);
                    alpha = max(alpha, inner);
                }

                fixed4 col;
                col.rgb = rgb * _FaceColor.rgb * i.color.rgb;
                col.a = saturate(alpha * _FaceColor.a * i.color.a);
                return col;
            }
            ENDCG
        }
    }

    Fallback "TextMeshPro/Distance Field"
}
