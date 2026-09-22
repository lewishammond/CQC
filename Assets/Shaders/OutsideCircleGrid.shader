Shader "CQC/UI/OutsideCircleGrid"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _CutoutCenter ("Cutout Center", Vector) = (0,0,0,0)
        _CutoutRadius ("Cutout Radius", Float) = 0
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata_t
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 localPosition : TEXCOORD0;
            };

            fixed4 _Color;
            float4 _CutoutCenter;
            float _CutoutRadius;

            v2f vert(appdata_t input)
            {
                v2f output;
                output.vertex = UnityObjectToClipPos(input.vertex);
                output.color = input.color * _Color;
                output.localPosition = input.vertex.xy;
                return output;
            }

            fixed4 frag(v2f input) : SV_Target
            {
                clip(distance(input.localPosition, _CutoutCenter.xy) - _CutoutRadius);
                return input.color;
            }
            ENDCG
        }
    }
}
