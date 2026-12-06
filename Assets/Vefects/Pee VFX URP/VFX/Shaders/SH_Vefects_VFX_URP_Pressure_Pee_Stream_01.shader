Shader "Vefects/SH_Vefects_VFX_URP_Pressure_Pee_Stream_01"
{
    Properties
    {
        _PressureTexture("Pressure Water Texture", 2D) = "white" {}
        _Color01("Water Color", Color) = (0.72,0.9,1,1)
        _OpacityMult("Opacity", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            TEXTURE2D(_PressureTexture); SAMPLER(sampler_PressureTexture);
            CBUFFER_START(UnityPerMaterial)
                float4 _PressureTexture_ST;
                half4 _Color01;
                half _OpacityMult;
            CBUFFER_END
            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = TRANSFORM_TEX(input.uv, _PressureTexture);
                output.color = input.color;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                half4 water = SAMPLE_TEXTURE2D(_PressureTexture, sampler_PressureTexture, input.uv);
                return half4(water.rgb * input.color.rgb * _Color01.rgb, water.a * input.color.a * _OpacityMult);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
