Shader "OutpostZero/LongbowToon"
{
    Properties { _ReferenceArt ("Longbow reference", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _ReferenceArt;

            struct Vertex
            {
                float4 position : POSITION;
                float3 normal : NORMAL;
                fixed4 paint : COLOR;
                float3 surface : TEXCOORD0;
            };
            struct Fragment
            {
                float4 position : SV_POSITION;
                float3 normal : TEXCOORD0;
                float3 surface : TEXCOORD1;
                float3 local : TEXCOORD2;
                fixed4 paint : COLOR;
            };

            Fragment vert(Vertex input)
            {
                Fragment output;
                output.position = UnityObjectToClipPos(input.position);
                output.normal = UnityObjectToWorldNormal(input.normal);
                output.surface = input.surface;
                output.local = input.position.xyz;
                output.paint = input.paint;
                return output;
            }

            fixed4 Reference(float2 pixel)
            {
                return tex2D(_ReferenceArt, float2(pixel.x / 2172, 1 - pixel.y / 724));
            }

            fixed4 frag(Fragment input) : SV_Target
            {
                float3 normal = normalize(input.normal);
                float3 view = normalize(UNITY_MATRIX_V[2].xyz);
                float light = dot(normal, normalize(float3(-0.4, 0.86, -0.5)));
                float rim = smoothstep(0.38, 0.82, 1 - saturate(dot(normal, view)));
                float shade = .77 + .16 * smoothstep(-.16, -.07, light)
                    + .10 * smoothstep(.36, .43, light);
                float3 color = input.paint.rgb * shade;
                float2 uv = input.surface.xy;
                if (input.surface.z > .5 && input.surface.z < 1.5)
                {
                    // Strand groups converge at the crown. The sheen band follows each lock's curved UV.
                    float bend = .55 * sin(uv.y * 3.14);
                    float locks = sin((uv.x * 8 + bend) * 6.283);
                    float strand = smoothstep(.65, .93, locks) * smoothstep(.02, .22, uv.y);
                    float band = 1 - smoothstep(.045, .135, abs(uv.y - .31 + locks * .037));
                    color *= .92 + .14 * strand + .12 * band;
                    color += band * strand * float3(.075, .066, .092);
                }
                else if (input.surface.z > 1.5 && input.surface.z < 2.5)
                {
                    // Broad satin highlights and stitched panel borders remain legible at sprite scale.
                    float ribs = abs(sin(uv.x * 12.566 + sin(uv.y * 3.14) * .18));
                    float seam = (1 - smoothstep(.025, .11, ribs)) * smoothstep(.08, .23, uv.y)
                        * (1 - smoothstep(.78, .94, uv.y));
                    float gloss = smoothstep(.59, .77, dot(normal, normalize(view + float3(-.28,.8,-.38))));
                    color = color * (1 - .27 * seam) + gloss * float3(.068,.048,.093);
                }
                else if (input.surface.z > 2.5 && input.surface.z < 3.5)
                {
                    float edge = 1 - smoothstep(.025, .09, abs(abs(uv.y - .5) - .31));
                    color += edge * float3(.07,.055,.073);
                }
                else if (input.surface.z > 3.5 && input.surface.z < 4.5)
                {
                    // Blend original front, profile and rear paintings in head-local space
                    // so the face and bob stay attached during every turn.
                    float3 p = input.local;
                    float z = sin(uv.x * 6.283185);
                    float front = smoothstep(.12,.72,-z);
                    float back = smoothstep(.13,.73,z);
                    float y = 105 - p.y * 333;
                    fixed4 face = Reference(float2(248 + p.x * 423,y));
                    fixed4 profile = Reference(float2(1056 - p.z * 342,y));
                    fixed4 rear = Reference(float2(1921 - p.x * 408,y));
                    color = lerp(color, profile.rgb, saturate(profile.a * 2));
                    color = lerp(color, face.rgb, front * saturate(face.a * 2));
                    color = lerp(color, rear.rgb, back * saturate(rear.a * 2));
                    color *= .91 + shade * .09;
                }
                else if (input.surface.z > 4.5 && input.surface.z < 5.5)
                {
                    float z = sin(uv.x * 6.283185);
                    float3 p = input.local;
                    float y = 313 - p.y * 328;
                    fixed4 jacket = Reference(float2(248 + p.x * 345,y));
                    float front = smoothstep(.16,.77,-z);
                    color = lerp(color, jacket.rgb * (.91 + shade * .09), front * jacket.a);
                    float x = p.x / .18;
                    float strap = min(abs(x - (uv.y - .46) * 2.5),abs(x + (uv.y - .46) * 2.5));
                    float harness = (1 - smoothstep(.11,.18,strap)) *
                        smoothstep(.21,.31,uv.y) * (1 - smoothstep(.79,.87,uv.y)) * smoothstep(.18,.65,z);
                    color = lerp(color, float3(.34,.286,.335) * shade, harness);
                }
                else if (input.surface.z > 5.5)
                {
                    // Paint along each garment's full circumference, through its flexing joint.
                    bool leg = input.surface.z > 6.5;
                    float outside = input.surface.z > 7.5 ? .035 : .465;
                    float phase = leg ? outside + sin(uv.y * 4.6) * .025 : .74;
                    float distance = abs(frac(uv.x - phase + .5) - .5);
                    float piping = (1 - smoothstep(.017,.033,distance)) *
                        smoothstep(.14,.20,uv.y) * (1 - smoothstep(.82,.90,uv.y));
                    float bandAt = leg ? .23 : .88;
                    float strap = 1 - smoothstep(.032,.048,abs(uv.y - bandAt));
                    float edge = (1 - smoothstep(.004,.012,abs(abs(uv.y-bandAt) - .037)));
                    float boot = leg ? smoothstep(.86,.91,uv.y) : 0;
                    color = lerp(color, float3(.62,.40,.83) * shade, piping * (leg ? .91 : .36));
                    color = lerp(color, float3(.225,.19,.252) * shade, max(boot,strap * .88));
                    color += edge * float3(.18,.15,.19);
                }
                color += rim * float3(.033,.025,.049) * saturate(.35 + normal.y);
                return fixed4(color, 1);
            }
            ENDCG
        }
    }
}
