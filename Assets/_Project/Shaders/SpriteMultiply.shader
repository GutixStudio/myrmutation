// Multiplica lo que ya está dibujado debajo por el sprite (textura × color de vértice): las piezas del túnel en gris
// oscurecen el subsuelo y la superficie sin taparlos. Sin luces. Lo de encima (salas, hormigas, grietas...) no se oscurece:
// se dibuja después. Donde el sprite es transparente sale blanco, que no cambia nada (con DstColor Zero, un negro
// transparente lo dejaría negro).
Shader "Myrmutation/SpriteMultiply"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend DstColor Zero
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            struct Attributes { float3 positionOS : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS);
                o.color = i.color;   // color del tile × color del Tilemap
                o.uv = i.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv) * i.color;
                return half4(lerp(half3(1, 1, 1), c.rgb, c.a), 1);
            }
            ENDHLSL
        }
    }
}
