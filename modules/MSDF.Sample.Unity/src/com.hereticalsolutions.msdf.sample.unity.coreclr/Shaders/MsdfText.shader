Shader "MSDF/Text"
{
    Properties
    {
        _MainTex ("Atlas", 2D) = "white" {}
        _DistanceRange ("Distance range (texels)", Float) = 4
        _SamplePointSize ("Sample point size", Float) = 32
        _OutlineWidthEm ("Outline width (em)", Range(0, 0.25)) = 0
        _OutlineColor ("Outline color", Color) = (0,0,0,1)
        _AtlasSize ("Atlas size", Vector) = (0,0,0,0)
        [Toggle] _UseMedian ("Median-corrected sampling", Float) = 1
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
            "RenderPipeline" = "UniversalPipeline"
        }

        LOD 100
        ZWrite Off
        Cull Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "MSDFText"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _AtlasSize;
                float  _DistanceRange;
                float  _SamplePointSize;
                float  _OutlineWidthEm;
                float4 _OutlineColor;
                float  _UseMedian;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv0 : TEXCOORD0;
                float2 uv1 : TEXCOORD1;
                float4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 flatFlag : TEXCOORD1;
                float4 color : COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float Median(float r, float g, float b)
            {
                return max(min(r, g), min(max(r, g), b));
            }

            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = TRANSFORM_TEX(v.uv0, _MainTex);
                o.flatFlag = v.uv1;
                o.color = v.color;
                return o;
            }

            float4 Frag(Varyings i) : SV_Target
            {
                // Underline / strikethrough are flat coloured quads, not distance fields.
                if (i.flatFlag.x > 0.5)
                    return i.color;

                float3 rgb = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).rgb;

                // MSDF stores three orthogonal edge distances in RGB. The median recovers the true
                // signed distance at corners, where any single channel is wrong.
                float signedDistance = _UseMedian > 0.5 ? Median(rgb.r, rgb.g, rgb.b) : rgb.g;
                signedDistance -= 0.5;

                // Texels crossed by one screen pixel. Derivatives make this resolution independent,
                // so the same atlas stays crisp whether rendered at 16 or 400 pixels tall.
                float2 texelDelta = abs(ddx(i.uv)) * _AtlasSize.xy;
                float texelsPerPixel = max(length(texelDelta), 1e-5);

                // _DistanceRange is the FULL width of the encoded range, so the atlas gradient is
                // exactly 1/_DistanceRange per texel.
                float distanceInPixels = (signedDistance * _DistanceRange) / texelsPerPixel;

                // The field cannot represent distances beyond the encoded range: the texture clamps,
                // so sd bottoms out at -0.5 at the quad border. An outline wider than half the range
                // therefore never fades to zero coverage and fills the whole quad with the outline
                // colour. 0.45 leaves a margin so the border still reaches zero.
                float maxOutlineTexels = _DistanceRange * 0.45;
                float outlineTexels = min(_OutlineWidthEm * _SamplePointSize, maxOutlineTexels);
                float outlineInPixels = outlineTexels / texelsPerPixel;

                float face = saturate(distanceInPixels + 0.5);
                float coverage = saturate(distanceInPixels + outlineInPixels + 0.5);

                float4 outColor;
                outColor.rgb = lerp(_OutlineColor.rgb, i.color.rgb, face);
                // With no outline requested, coverage equals face and the outline alpha is ignored,
                // so a transparent outline colour cannot black out the glyph.
                outColor.a = max(face, coverage * _OutlineColor.a) * i.color.a;
                return outColor;
            }
            ENDHLSL
        }
    }

    Fallback "Universal Render Pipeline/Unlit"
}
