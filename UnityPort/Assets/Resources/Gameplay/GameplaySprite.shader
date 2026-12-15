Shader "Hidden/OutpostZero/GameplaySprite"
{
    Properties { _MainTex ("Character sheet", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" }
        Cull Off ZWrite Off ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _Crop, _Motion, _Geometry;
            fixed4 _Tint;

            struct Input
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 vertex : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings vert(Input input)
            {
                Varyings output;
                output.vertex = UnityObjectToClipPos(input.vertex);
                output.uv = input.uv;
                return output;
            }

            fixed4 frag(Varyings input) : SV_Target
            {
                float2 sampleUv = (input.uv - 0.5) / _Geometry.xy + 0.5;

                // Rotate around the feet, preserving pixel aspect ratio.
                float2 center = float2(0.5, 0);
                float2 offset = (sampleUv - center) * float2(_Geometry.z, 1);
                float sine, cosine;
                sincos(_Motion.w, sine, cosine);
                offset = float2(offset.x * cosine - offset.y * sine, offset.x * sine + offset.y * cosine);
                sampleUv = center + offset / float2(_Geometry.z, 1);

                float heightFromTop = 1 - sampleUv.y;
                float lower = smoothstep(_Geometry.w, 1.02, heightFromTop);
                float side = smoothstep(0.33, 0.67, sampleUv.x) * 2 - 1;
                float stride = _Motion.x * lower * side;
                sampleUv.x -= (_Motion.x * (1 - heightFromTop) * 0.019 + stride * 0.048);
                sampleUv.y -= max(0, stride) * 0.076;
                if (_Motion.z < 0) sampleUv.x = 1 - sampleUv.x;
                if (any(sampleUv < 0) || any(sampleUv > 1)) return 0;
                return tex2D(_MainTex, _Crop.xy + sampleUv * _Crop.zw) * _Tint;
            }
            ENDCG
        }
    }
}
