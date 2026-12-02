// Parede com duas faixas, projetada pelo mundo como o Triplanar (não estica em caixas com escalas diferentes).
// Abaixo da "Altura da divisão" usa a textura de baixo (por exemplo blocos de betão); acima usa a de cima
// (chapa ondulada nas paredes exteriores, blocos pintados nas divisórias).
// "Rodar textura de cima" troca os eixos da imagem: as nervuras horizontais da chapa ficam verticais.
Shader "GolpeCalculado/Parede em duas faixas"
{
    Properties
    {
        [Header(Faixa de baixo)]
        _LowColor ("Cor", Color) = (1,1,1,1)
        _LowTex ("Textura", 2D) = "white" {}
        [Normal] _LowBump ("Relevo", 2D) = "bump" {}
        _LowTile ("Tamanho da textura (m)", Float) = 1.6
        _LowGloss ("Brilho", Range(0,1)) = 0.1
        _LowMetal ("Metálico", Range(0,1)) = 0
        [Header(Faixa de cima)]
        _HighColor ("Cor", Color) = (1,1,1,1)
        _HighTex ("Textura", 2D) = "white" {}
        [Normal] _HighBump ("Relevo", 2D) = "bump" {}
        _HighTile ("Tamanho da textura (m)", Float) = 1.6
        _HighGloss ("Brilho", Range(0,1)) = 0.1
        _HighMetal ("Metálico", Range(0,1)) = 0
        [Toggle] _HighRotate ("Rodar textura de cima", Float) = 0
        [Header(Divisao)]
        _SplitHeight ("Altura da divisão (m)", Float) = 1.2
        _SplitLine ("Largura do friso (m)", Float) = 0.05
        _LineColor ("Cor do friso", Color) = (0.2,0.2,0.2,1)
        _BumpScale ("Força do relevo", Float) = 1
        _Blend ("Suavidade nas arestas", Range(1,16)) = 6
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 200
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0

        sampler2D _LowTex, _LowBump, _HighTex, _HighBump;
        fixed4 _LowColor, _HighColor, _LineColor;
        half _LowTile, _LowGloss, _LowMetal, _HighTile, _HighGloss, _HighMetal, _HighRotate;
        half _SplitHeight, _SplitLine, _BumpScale, _Blend;

        struct Input { float3 worldPos; float3 worldNormal; INTERNAL_DATA };

        float3 WorldToTangent(Input IN, float3 n)
        {
            float3x3 t2w = float3x3(WorldNormalVector(IN, float3(1,0,0)), WorldNormalVector(IN, float3(0,1,0)), WorldNormalVector(IN, float3(0,0,1)));
            return normalize(mul(t2w, n));
        }

        void Sample(sampler2D tex, sampler2D bump, float3 pos, float3 wn, float3 w, float tile, bool rotate, out fixed3 albedo, out float3 normal)
        {
            float3 p = pos / max(tile, 0.01);
            float2 uvX = p.zy, uvY = p.xz, uvZ = p.xy;
            if (rotate) { uvX = uvX.yx; uvZ = uvZ.yx; }
            albedo = (tex2D(tex, uvX) * w.x + tex2D(tex, uvY) * w.y + tex2D(tex, uvZ) * w.z).rgb;
            half3 nX = UnpackScaleNormal(tex2D(bump, uvX), _BumpScale);
            half3 nY = UnpackScaleNormal(tex2D(bump, uvY), _BumpScale);
            half3 nZ = UnpackScaleNormal(tex2D(bump, uvZ), _BumpScale);
            if (rotate) { nX.xy = nX.yx; nZ.xy = nZ.yx; }
            nX = half3(nX.xy + wn.zy, abs(nX.z) * wn.x);
            nY = half3(nY.xy + wn.xz, abs(nY.z) * wn.y);
            nZ = half3(nZ.xy + wn.xy, abs(nZ.z) * wn.z);
            normal = normalize(nX.zyx * w.x + nY.xzy * w.y + nZ.xyz * w.z);
        }

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            float3 wn = WorldNormalVector(IN, float3(0,0,1));
            float3 w = pow(abs(wn), _Blend);
            w /= (w.x + w.y + w.z);
            bool high = IN.worldPos.y > _SplitHeight;
            fixed3 c; float3 n;
            if (high) { Sample(_HighTex, _HighBump, IN.worldPos, wn, w, _HighTile, _HighRotate > 0.5, c, n); c *= _HighColor.rgb; }
            else { Sample(_LowTex, _LowBump, IN.worldPos, wn, w, _LowTile, false, c, n); c *= _LowColor.rgb; }
            bool frieze = abs(IN.worldPos.y - _SplitHeight) < _SplitLine * 0.5 && w.y < 0.5;
            o.Albedo = frieze ? _LineColor.rgb : c;
            o.Normal = WorldToTangent(IN, frieze ? wn : n);
            o.Metallic = high ? _HighMetal : _LowMetal;
            o.Smoothness = high ? _HighGloss : _LowGloss;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
