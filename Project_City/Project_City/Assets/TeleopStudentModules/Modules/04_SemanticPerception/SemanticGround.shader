// STUDENT 4 — Colors the ground by brightness of its original texture:
// dark asphalt / yellow lines = road, light concrete / snow = sidewalk.
Shader "Student4/SemanticGround"
{
    Properties
    {
        _MainTex ("Original ground texture", 2D) = "white" {}
        _RoadColor ("Road color", Color) = (0.55, 0.56, 0.58, 1)
        _SidewalkColor ("Sidewalk color", Color) = (0.82, 0.82, 0.84, 1)
        _Threshold ("Asphalt brightness threshold", Range(0, 1)) = 0.45
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex; float4 _MainTex_ST;
            fixed4 _RoadColor, _SidewalkColor;
            float _Threshold;

            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.texcoord, _MainTex);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed3 c = tex2D(_MainTex, i.uv).rgb;
                float brightness = dot(c, float3(0.299, 0.587, 0.114));
                float saturation = max(c.r, max(c.g, c.b)) - min(c.r, min(c.g, c.b));
                bool isRoad = brightness < _Threshold || saturation > 0.25;  // asphalt or yellow lines
                return isRoad ? _RoadColor : _SidewalkColor;
            }
            ENDCG
        }
    }
}