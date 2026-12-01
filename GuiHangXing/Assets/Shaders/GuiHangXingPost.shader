Shader "GuiHangXing/PostFX"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _HeatHaze ("Heat Haze", Range(0, 1)) = 0
    }

    SubShader
    {
        Cull Off
        ZWrite Off
        ZTest Always

        // ------------------------------------------------------------
        // (comment)
        // ------------------------------------------------------------
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 2.0
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _BloomThreshold;
            float _BloomKnee;

            half4 frag(v2f_img i) : SV_Target
            {
                half4 color = tex2D(_MainTex, i.uv);
                half luma = dot(color.rgb, half3(0.2126, 0.7152, 0.0722));
                half soft = max(0.0, luma - _BloomThreshold);
                soft = soft * soft / max(_BloomKnee, 0.0001);
                half weight = soft / max(luma, 0.0001);
                return half4(color.rgb * weight, 1.0);
            }
            ENDCG
        }

        // ------------------------------------------------------------
        // (comment)
        // ------------------------------------------------------------
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 2.0
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _TexelSize;
            float4 _BlurDir;

            half4 frag(v2f_img i) : SV_Target
            {
                float2 texel = _TexelSize.xy * _BlurDir.xy;
                half3 sum = tex2D(_MainTex, i.uv).rgb * 0.227027;
                sum += tex2D(_MainTex, i.uv + texel * 1.3846154).rgb * 0.3162162;
                sum += tex2D(_MainTex, i.uv - texel * 1.3846154).rgb * 0.3162162;
                sum += tex2D(_MainTex, i.uv + texel * 3.2307692).rgb * 0.0702703;
                sum += tex2D(_MainTex, i.uv - texel * 3.2307692).rgb * 0.0702703;
                return half4(sum, 1.0);
            }
            ENDCG
        }

        // ------------------------------------------------------------
        // (comment)
        // ------------------------------------------------------------
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 2.0
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            sampler2D _BloomTexA;
            sampler2D _BloomTexB;
            float4 _MainTex_TexelSize;
            float _BloomStrength;
            float _Exposure;
            float _Saturation;
            float _Contrast;
            float _Vignette;
            float _Grain;
            float4 _ShadowTint;
            float4 _HighlightTint;
            float _Fade;
            float _HeatHaze;

            float3 ACESFilm(float3 x)
            {
                const float a = 2.51;
                const float b = 0.03;
                const float c = 2.43;
                const float d = 0.59;
                const float e = 0.14;
                return saturate((x * (a * x + b)) / (x * (c * x + d) + e));
            }

            half4 frag(v2f_img i) : SV_Target
            {
                float2 uv = i.uv;
                float haze = saturate(_HeatHaze);
                if (haze > 0.001)
                {
                    // 热浪只作用在画面下半部（发动机方向），幅度克制，避免整体画面抖动。
                    float mask = saturate(1.0 - uv.y * 1.6) * haze;
                    float2 offset = float2(
                        sin(uv.y * 160.0 + _Time.y * 24.0),
                        cos(uv.x * 130.0 + _Time.y * 20.0)) * (0.00055 * mask);
                    uv += offset;
                }

                half3 src = tex2D(_MainTex, uv).rgb;
                half3 bloomA = tex2D(_BloomTexA, i.uv).rgb;
                half3 bloomB = tex2D(_BloomTexB, i.uv).rgb;
                half3 bloom = bloomA * 0.65 + bloomB * 0.45;

                half3 color = src + bloom * _BloomStrength;
                color *= _Exposure;
                color = ACESFilm(color);

                // (comment)
                half luma = dot(color, half3(0.2126, 0.7152, 0.0722));
                half shadowMask = saturate(1.0 - luma);
                color = lerp(color, color * _ShadowTint.rgb, shadowMask * 0.55);
                color = lerp(color, color * _HighlightTint.rgb, saturate(luma) * 0.45);

                // (comment)
                color = lerp(half3(luma, luma, luma), color, _Saturation);
                color = (color - 0.5) * _Contrast + 0.5;

                // (comment)
                float2 d = i.uv - 0.5;
                half vig = saturate(1.0 - dot(d, d) * _Vignette * 2.2);
                color *= vig;

                // (comment)
                half noise = frac(sin(dot(i.uv * _ScreenParams.xy + _Time.y * 37.0, half2(12.9898, 78.233))) * 43758.5453);
                color += (noise - 0.5) * _Grain;

                // (comment)
                color = lerp(color, half3(0.0, 0.0, 0.0), saturate(_Fade));

                return half4(max(color, 0.0), 1.0);
            }
            ENDCG
        }
    }

    Fallback Off
}