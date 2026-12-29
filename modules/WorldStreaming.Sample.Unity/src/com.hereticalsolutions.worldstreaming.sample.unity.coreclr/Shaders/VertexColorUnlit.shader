Shader "Heretical/Samples/VertexColorUnlit"
{
	Properties
	{
		_Tint ("Tint", Color) = (1, 1, 1, 1)
	}

	SubShader
	{
		Tags
		{
			"RenderType" = "Opaque"
			"RenderPipeline" = "UniversalPipeline"
			"Queue" = "Geometry"
		}

		Pass
		{
			Name "ForwardUnlit"
			Tags { "LightMode" = "UniversalForward" }

			HLSLPROGRAM

			#pragma vertex vert
			#pragma fragment frag

			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

			CBUFFER_START(UnityPerMaterial)
				float4 _Tint;
			CBUFFER_END

			struct Attributes
			{
				float4 positionOS : POSITION;
				float4 color : COLOR;
			};

			struct Varyings
			{
				float4 positionCS : SV_POSITION;
				float4 color : COLOR;
			};

			Varyings vert (Attributes input)
			{
				Varyings output;

				output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
				output.color = input.color * _Tint;

				return output;
			}

			half4 frag (Varyings input) : SV_Target
			{
				return half4(input.color);
			}

			ENDHLSL
		}
	}

	// Fallback for the built-in pipeline (and for the materializer's
	// Shader.Find when URP passes are stripped): raw vertex color, no lighting.
	SubShader
	{
		Tags { "RenderType" = "Opaque" }

		Pass
		{
			CGPROGRAM

			#pragma vertex vert
			#pragma fragment frag

			struct appdata
			{
				float4 vertex : POSITION;
				float4 color : COLOR;
			};

			struct v2f
			{
				float4 pos : SV_POSITION;
				float4 color : COLOR;
			};

			float4 _Tint;

			v2f vert (appdata input)
			{
				v2f output;

				output.pos = UnityObjectToClipPos(input.vertex);
				output.color = input.color * _Tint;

				return output;
			}

			fixed4 frag (v2f input) : SV_Target
			{
				return input.color;
			}

			ENDCG
		}
	}
}
