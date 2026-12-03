Shader "SpartaPlanet/TerrainSurface"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _GroundTex ("Ground", 2D) = "white" {}
        _RoadTex ("Road", 2D) = "white" {}
        _RoadMask ("Road mask", 2D) = "black" {}
        _MapRect ("Map rectangle", Vector) = (0,0,33,25)
        _TextureScale ("World texture size", Float) = 4
        _TextureOffset ("Seed offset", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            Tags { "LightMode"="Universal2D" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_GroundTex); SAMPLER(sampler_GroundTex);
            TEXTURE2D(_RoadTex); SAMPLER(sampler_RoadTex);
            TEXTURE2D(_RoadMask); SAMPLER(sampler_RoadMask);
            CBUFFER_START(UnityPerMaterial)
                float4 _MapRect;
                float4 _TextureOffset;
                float _TextureScale;
            CBUFFER_END
            struct Attributes { float3 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 world : TEXCOORD0; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 world = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(world);
                output.world = world.xy;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.world / max(_TextureScale, 0.01) + _TextureOffset.xy;
                // Mirror wrapping samples the same edge on both sides of a texture boundary.
                half3 ground = SAMPLE_TEXTURE2D(_GroundTex, sampler_GroundTex, uv).rgb;
                half3 road = SAMPLE_TEXTURE2D(_RoadTex, sampler_RoadTex, uv).rgb;
                float2 maskUV = (input.world - _MapRect.xy) / _MapRect.zw;
                half blend = SAMPLE_TEXTURE2D(_RoadMask, sampler_RoadMask, maskUV).r;
                return half4(lerp(ground, road, blend), 1);
            }
            ENDHLSL
        }
    }
}
