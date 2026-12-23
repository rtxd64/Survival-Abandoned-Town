Shader "Survival/Atmosphere Sky"
{
    Properties
    {
        _TopColor ("Zenith", Color) = (0.15,0.3,0.5,1)
        _HorizonColor ("Horizon", Color) = (0.5,0.6,0.7,1)
        _BottomColor ("Below horizon", Color) = (0.12,0.15,0.14,1)
        _SunDirection ("Sun direction", Vector) = (0,1,0,0)
        _SunColor ("Sun color", Color) = (1,0.8,0.5,1)
        _Day ("Daylight", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _TopColor, _HorizonColor, _BottomColor, _SunDirection, _SunColor;
            float _Day;
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }
            float hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float3 color = lerp(_HorizonColor.rgb, _TopColor.rgb, pow(saturate(d.y), 0.65));
                color = lerp(color, _BottomColor.rgb, saturate(-d.y * 5));
                float3 sun = normalize(_SunDirection.xyz);
                float s = dot(d, sun);
                color += _SunColor.rgb * (_Day * (smoothstep(0.9993, 0.9997, s) + pow(saturate(s), 64) * 0.22));
                float moon = dot(d, -sun);
                color += float3(0.67,0.76,0.92) * (1 - _Day) * smoothstep(0.9994, 0.9997, moon);
                float3 grid = d * 420;
                float star = hash31(floor(grid));
                float starWeight = 1 - smoothstep(0.12, 0.42, length(frac(grid) - 0.5));
                color += step(0.996, star) * starWeight * (1 - _Day) * smoothstep(0.02, 0.25, d.y) * 0.8;
                return fixed4(color, 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
