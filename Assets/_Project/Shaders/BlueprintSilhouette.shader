// Silueta de las hormigas sobre el plano del modo Construcción (BlueprintOverlay): color plano _Color con la forma
// (alfa) del sprite y el alfa del color del SpriteRenderer, para que los fundidos sigan funcionando. Sin luces.
// Respeta flipX / flipY del SpriteRenderer (UnityFlipSprite), como los shaders de sprites de URP.
Shader "Myrmutation/BlueprintSilhouette"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Color", Color) = (0.91, 0.957, 1, 1)
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            // UnityFlipSprite, SetUpSpriteInstanceProperties y unity_SpriteColor (como Sprite-Unlit-Default de URP).
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            // En UnityPerMaterial (SRP Batcher): fuera de él, el agrupado dinámico dibujaba todas las capas de la hormiga
            // con la textura de la primera (A13).
            CBUFFER_START(UnityPerMaterial)
            float4 _Color;
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float alpha : COLOR; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(i);
                // En Unity 6 flipX no cambia la malla: lo aplica el shader. Sin esto la silueta salía sin voltear
                // (hormigas de espaldas en los pozos verticales).
                SetUpSpriteInstanceProperties();
                float3 positionOS = UnityFlipSprite(i.positionOS, unity_SpriteProps.xy);
                o.positionCS = TransformObjectToHClip(positionOS);
                // El color del SpriteRenderer puede llegar por unity_SpriteColor y no por el color del vértice.
                o.alpha = i.color.a * unity_SpriteColor.a;
                o.uv = i.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float a = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).a * i.alpha * _Color.a;
                return half4(_Color.rgb, a);
            }
            ENDHLSL
        }
    }
}
