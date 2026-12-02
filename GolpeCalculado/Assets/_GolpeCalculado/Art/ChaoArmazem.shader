// Chão do armazém: betão projetado de cima (como o Triplanar) com um mapa de sujidade pintado à medida do armazém.
// O mapa cobre o retângulo "Área do mapa" (x, z, largura, profundidade em metros):
//   vermelho = sujidade e marcas de pneus (escurece), verde = manchas de óleo (escurece e brilha), azul = variação larga de tom.
Shader "GolpeCalculado/Chão armazém"
{
    Properties
    {
        _Color ("Cor", Color) = (1,1,1,1)
        _MainTex ("Textura", 2D) = "white" {}
        [Normal] _BumpMap ("Relevo (normal map)", 2D) = "bump" {}
        _BumpScale ("Força do relevo", Float) = 1
        _Glossiness ("Brilho", Range(0,1)) = 0.15
        _TileSize ("Tamanho da textura (m)", Float) = 3
        _DirtMap ("Mapa de sujidade", 2D) = "black" {}
        _DirtRect ("Área do mapa (x, z, largura, profundidade)", Vector) = (12, 0, 48, 62)
        _DirtStrength ("Força da sujidade", Range(0,1)) = 0.55
        _OilDarken ("Óleo: escurecer", Range(0,1)) = 0.6
        _OilGloss ("Óleo: brilho", Range(0,1)) = 0.6
        _Variation ("Variação de tom", Range(0,1)) = 0.35
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 200
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0

        sampler2D _MainTex, _BumpMap, _DirtMap;
        fixed4 _Color;
        float4 _DirtRect;
        half _BumpScale, _Glossiness, _TileSize, _DirtStrength, _OilDarken, _OilGloss, _Variation;

        struct Input { float3 worldPos; };

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            float2 uv = IN.worldPos.xz / max(_TileSize, 0.01);
            fixed3 c = tex2D(_MainTex, uv).rgb * _Color.rgb;
            float2 duv = (IN.worldPos.xz - _DirtRect.xy) / max(_DirtRect.zw, 0.01);
            fixed3 d = tex2D(_DirtMap, saturate(duv)).rgb;
            c *= lerp(1 - _Variation * 0.5, 1 + _Variation * 0.5, d.b);
            c *= 1 - d.r * _DirtStrength;
            c *= 1 - d.g * _OilDarken;
            o.Albedo = c;
            o.Normal = UnpackScaleNormal(tex2D(_BumpMap, uv), _BumpScale * (1 - d.g * 0.7));
            o.Metallic = 0;
            o.Smoothness = lerp(_Glossiness, _OilGloss, d.g);
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
