Shader "GuiHangXing/DuskSky"
{
    Properties
    {
        _TopColor ("Top Color", Color) = (0.04, 0.09, 0.22, 1)
        _MidColor ("Mid Color", Color) = (0.18, 0.36, 0.55, 1)
        _HorizonColor ("Horizon Color", Color) = (0.95, 0.62, 0.35, 1)
        _GroundColor ("Ground Color", Color) = (0.05, 0.05, 0.06, 1)
        _SunColor ("Sun Color", Color) = (1, 0.62, 0.30, 1)
        _SunDir ("Sun Direction", Vector) = (-0.55, 0.12, -0.82, 0)
        _SunSize ("Sun Size", Range(0.0005, 0.2)) = 0.02
        _HazePower ("Sun Haze Power", Range(1, 60)) = 8
        _Exposure ("Exposure", Range(0.1, 3)) = 1.0
    }

    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 dir : TEXCOORD0;
            };

            float4 _TopColor;
            float4 _MidColor;
            float4 _HorizonColor;
            float4 _GroundColor;
            float4 _SunColor;
            float4 _SunDir;
            float _SunSize;
            float _HazePower;
            float _Exposure;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 dir = normalize(i.dir);
                float h = dir.y;

                // (comment)
                float3 col = lerp(_HorizonColor.rgb, _MidColor.rgb, smoothstep(-0.02, 0.30, h));
                col = lerp(col, _TopColor.rgb, smoothstep(0.30, 0.92, h));

                // (comment)
                col = lerp(col, _GroundColor.rgb, saturate(smoothstep(0.0, -0.22, h)));

                // (comment)
                float sun = saturate(dot(dir, normalize(_SunDir.xyz)));
                float disc = pow(sun, lerp(900.0, 180.0, saturate(_SunSize * 30.0)));
                float haze = pow(sun, _HazePower);
                col += _SunColor.rgb * disc * 6.0 * _Exposure;
                col += _SunColor.rgb * haze * 0.22 * _Exposure;

                // (comment)
                float horizonBand = exp(-abs(h) * 16.0);
                col += _HorizonColor.rgb * horizonBand * 0.10;

                col *= _Exposure;
                return fixed4(col, 1.0);
            }
            ENDCG
        }
    }

    Fallback Off
}