// The moving stages the shop sells, drawn on the sprite that otherwise shows the default stage (default.png). They
// use that picture's own coordinates: 2048 x 2048, y down, the lane ending at (1024, 516); see
// docs/plans/live-backgrounds.md. Everything is a function of _StageTime, the stage's own clock: it runs from the
// music-info page until the scene is left and stops only while the live is paused. The project renders in gamma space, so the colours are the interface's tokens
// as written.
Shader "OpenSekai/Live/Stage"
{
    Properties
    {
        [PerRendererData] _MainTex ("Default stage", 2D) = "black" {}
        _StageMode ("1 deep space, 2 aurora plain, 3 orbit tunnel, 4 prism corridor", Float) = 1
        _StageTime ("Stage clock in seconds", Float) = 0
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Cull Off
        Lighting Off
        ZWrite Off
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _StageMode;
            float _StageTime;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            static const float PI = 3.14159265;
            static const float2 FAR = float2(1024.0, 516.0);
            static const float LANE_SLOPE = 7.14 / 8.42;
            // How far apart the frames of the two ways through stand, and how many pass a second. A note crosses the
            // lane in well under a second; a frame takes about three to come from the cover card to the screen's edge.
            static const float TUNNEL_REACH = 3200.0, TUNNEL_SPEED = 0.8;
            static const float CORRIDOR_REACH = 2800.0, CORRIDOR_SPEED = 0.9;
            // How much of each stage's light is kept over the ground colour. At full strength they drew the eye
            // away from the notes; the planet is the only part of deep space that did, and the aurora plain was dark enough.
            static const float TUNNEL_CALM = 0.68, CORRIDOR_CALM = 0.42, PLANET_CALM = 0.45;

            static const float3 GROUND = float3(12, 15, 20) / 255.0;
            static const float3 PERIWINKLE = float3(120, 156, 255) / 255.0;
            static const float3 VIOLET = float3(172, 146, 255) / 255.0;
            static const float3 ROSE = float3(255, 150, 210) / 255.0;
            static const float3 TEAL = float3(110, 214, 192) / 255.0;
            static const float3 GLOW_BLUE = float3(37, 52, 92) / 255.0;
            static const float3 GLOW_VIOLET = float3(62, 46, 108) / 255.0;
            static const float3 GLOW_ROSE = float3(92, 42, 78) / 255.0;
            static const float3 PRISM_PINK = float3(255, 146, 214) / 255.0;
            static const float3 PRISM_VIOLET = float3(186, 158, 255) / 255.0;
            static const float3 PRISM_CYAN = float3(112, 224, 255) / 255.0;

            float hash(float n) { return frac(sin(n * 12.9898) * 43758.5453); }
            float hash2(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            // The interface's round glow: full in the middle, nothing at its rim.
            float light(float2 p, float2 c, float2 r)
            {
                float t = saturate(1.0 - length((p - c) / r));
                return t * t * (3.0 - 2.0 * t);
            }

            // 0 on the lane, 1 well clear of it.
            float laneClear(float2 p)
            {
                float edge = max(0.0, p.y - FAR.y) * LANE_SLOPE;
                return smoothstep(-20.0, 260.0, abs(p.x - FAR.x) - edge);
            }

            float3 prism(float t)
            {
                t = frac(t);
                float k = 1.0 - abs(t * 2.0 - 1.0);
                return k < 0.5 ? lerp(PRISM_PINK, PRISM_VIOLET, k * 2.0) : lerp(PRISM_VIOLET, PRISM_CYAN, k * 2.0 - 1.0);
            }

            float3 brand(float t)
            {
                return t < 0.55 ? PERIWINKLE : t < 0.86 ? VIOLET : ROSE;
            }

            // The ground and the light at the far end that every stage starts from.
            float3 farLight(float2 p, float3 wide, float3 main, float strength)
            {
                float3 c = GROUND;
                c = lerp(c, wide, 0.36 * strength * light(p, FAR, float2(1500.0, 1080.0)));
                c = lerp(c, main, 0.58 * strength * light(p, FAR - float2(0.0, 30.0), float2(1220.0, 780.0)));
                c = lerp(c, PERIWINKLE, 0.11 * strength * light(p, FAR, float2(800.0, 380.0)));
                return c;
            }

            // Round-ended points of light streaming away from the far end. Each slice of angle carries one; it starts
            // small and dim near the far end and stretches as it leaves. Returns its light and gives its tone.
            float stream(float2 d, float slices, float speed, float stretch, float seed, out float tone)
            {
                float r = length(d);
                float turn = atan2(d.y, d.x) / (2.0 * PI) + 0.5;
                float slice = floor(turn * slices);
                float h = hash(slice + seed * 71.0);
                tone = hash(slice * 3.7 + seed);
                float at = (slice + 0.25 + 0.5 * hash(slice * 1.9 + seed)) / slices;
                float travel = frac(h + _StageTime * speed * (0.6 + 0.8 * hash(slice * 5.3 + seed)));
                float head = 170.0 * exp(travel * 2.7);
                float size = 1.2 + 1.6 * hash(slice * 9.1 + seed);
                float tail = head * stretch;
                float across = abs(turn - at) * 2.0 * PI * r;
                float along = head - r;
                float body = smoothstep(size + 1.2, size - 0.2, across) * step(0.0, along) * saturate(1.0 - along / max(tail, 1.0));
                float tip = smoothstep(size + 1.2, size - 0.2, length(float2(across, along)));
                float fade = smoothstep(0.0, 0.25, travel) * smoothstep(1.0, 0.85, travel);
                return max(body * 0.8, tip) * fade * (0.25 + 0.75 * hash(slice * 2.3 + seed));
            }

            // A way through frames standing one behind the other: the depth a pixel looks at, the frame nearest to
            // it, and how far from that frame's line the pixel is, in pixels. metric is the pixel's apart from the
            // far end in the frame's own shape (a circle, a square, a diamond).
            void frames(float metric, float reach, float speed, out float id, out float apart, out float behind)
            {
                float depth = reach / max(metric, 1.0) + _StageTime * speed;
                id = floor(depth + 0.5);
                float offset = depth - id;
                apart = abs(offset) * metric * metric / reach;
                behind = offset;
            }

            // ---------------------------------------------------------------- 1: deep space

            float3 deepSpace(float2 p)
            {
                float2 d = p - FAR;
                float open = laneClear(p);
                float3 c = farLight(p, GLOW_VIOLET, GLOW_BLUE, 0.88);
                // Two clouds of light that drift a little.
                float sway = _StageTime * 0.05;
                c = lerp(c, GLOW_VIOLET, 0.6 * light(p, float2(1720.0 + 40.0 * sin(sway), 820.0 + 30.0 * cos(sway * 1.3)), float2(700.0, 520.0)));
                c = lerp(c, GLOW_ROSE, 0.34 * light(p, float2(300.0 + 50.0 * cos(sway * 0.8), 1380.0), float2(760.0, 460.0)));

                float tone;
                float stars = stream(d, 150.0, 0.035, 0.03, 1.0, tone);
                c += lerp(float3(1, 1, 1), brand(tone), 0.6) * stars * 0.75 * (0.25 + 0.75 * open);
                stars = stream(d, 90.0, 0.06, 0.06, 2.0, tone);
                c += lerp(float3(1, 1, 1), brand(tone), 0.5) * stars * 0.9 * (0.25 + 0.75 * open);

                // The planet: a tinted disc, one lighter band, a ring as a line and a satellite on it.
                float2 centre = float2(300.0, 1000.0);
                float2 q = p - centre;
                float radius = 104.0;
                float disc = smoothstep(radius + 1.0, radius - 1.0, length(q));
                float tilt = -0.32;
                float2 e = float2(q.x * cos(tilt) + q.y * sin(tilt), q.y * cos(tilt) - q.x * sin(tilt));
                float2 axes = float2(222.0, 52.0);
                float k0 = length(e / axes), k1 = length(e / (axes * axes));
                float ringDistance = abs(k0 * (k0 - 1.0) / max(k1, 1e-5));
                float front = step(0.0, e.y);
                float ring = smoothstep(2.4, 0.8, ringDistance) * lerp(1.0 - disc, 1.0, front);
                float3 face = lerp(float3(0.16, 0.2, 0.42), float3(0.3, 0.27, 0.6), saturate(0.5 - q.y / radius * 0.5));
                float band = smoothstep(9.0, 7.0, abs(e.y + 27.0)) * 0.5 + smoothstep(4.0, 2.5, abs(e.y - 41.0)) * 0.35;
                float3 sky = c;
                c = lerp(c, lerp(face, float3(0.5, 0.52, 0.86), band), disc);
                c = lerp(c, lerp(PERIWINKLE, float3(1, 1, 1), 0.35), disc * smoothstep(3.0, 0.5, abs(length(q) - radius + 1.5)) * 0.7);
                c = lerp(c, lerp(VIOLET, float3(1, 1, 1), 0.3), ring * 0.8);
                c = lerp(sky, c, PLANET_CALM);
                float around = _StageTime * 0.12;
                float2 moon = float2(cos(around), sin(around)) * axes;
                float moonBehind = step(moon.y, 0.0) * smoothstep(radius + 6.0, radius - 6.0, length(float2(moon.x * cos(tilt) - moon.y * sin(tilt), moon.x * sin(tilt) + moon.y * cos(tilt))));
                float moonDistance = length(e - moon);
                c += lerp(PERIWINKLE, float3(1, 1, 1), 0.6) * (smoothstep(5.5, 4.0, moonDistance) + 0.35 * exp(-moonDistance * moonDistance / 220.0)) * (1.0 - moonBehind) * PLANET_CALM;
                return c;
            }

            // ---------------------------------------------------------------- 2: aurora plain

            float3 auroraPlain(float2 p)
            {
                float2 d = p - FAR;
                float open = laneClear(p);
                float3 c = farLight(p, GLOW_VIOLET, GLOW_BLUE, 0.74);

                // The home page's aurora, hanging over the far part of the plain: three ribbons with rays in them.
                float3 tints[3] = { PERIWINKLE, VIOLET, ROSE };
                for (int i = 0; i < 3; i++)
                {
                    float fi = float(i);
                    float middle = 640.0 + fi * 96.0 + 46.0 * sin(p.x * 0.0041 + _StageTime * 0.13 + fi * 1.7)
                        + 22.0 * sin(p.x * 0.0093 - _StageTime * 0.09 + fi * 3.1);
                    float height = 70.0 + 26.0 * sin(p.x * 0.0027 + fi * 2.3 + _StageTime * 0.05);
                    float body = exp(-pow((p.y - middle) / height, 2.0));
                    float rise = smoothstep(middle + height * 0.2, middle - height * 2.2, p.y) * smoothstep(middle - height * 3.4, middle - height * 0.4, p.y);
                    float rays = 0.62 + 0.38 * sin(p.x * 0.045 + sin(p.x * 0.011 + _StageTime * 0.2 + fi) * 2.0);
                    float along = 0.5 + 0.5 * sin(p.x * 0.0036 - _StageTime * 0.07 + fi * 2.1);
                    float strength = (i == 2 ? 0.2 : 0.34) * (0.35 + 0.65 * along);
                    c += tints[i] * (body * 0.75 + rise * rays * 0.5) * strength * (0.35 + 0.65 * open);
                }

                // The plain: the lanes carried on to both sides, and lines across them rolling toward the player.
                float below = max(d.y, 1.0);
                float lanes = abs(d.x) / (below * LANE_SLOPE) * 6.0;
                float laneLine = abs(lanes - floor(lanes + 0.5)) * below * LANE_SLOPE / 6.0;
                float outside = smoothstep(5.6, 6.4, lanes) * smoothstep(34.0, 20.0, lanes);
                float id, apart, behind;
                frames(below, 2600.0, 1.1, id, apart, behind);
                float nearer = smoothstep(60.0, 420.0, d.y);
                float grid = max(smoothstep(1.8, 0.5, laneLine) * outside, smoothstep(2.0, 0.6, apart) * smoothstep(5.2, 6.6, lanes)) * nearer;
                float3 stroke = lerp(PERIWINKLE, VIOLET, saturate(d.y / 900.0));
                c += stroke * grid * 0.34 * smoothstep(1700.0, 500.0, abs(d.x));
                // Every fourth line across is the page's accent.
                float accent = step(0.5, frac(id * 0.25 + 0.125) < 0.25 ? 1.0 : 0.0);
                c += ROSE * accent * smoothstep(2.6, 0.8, apart) * smoothstep(5.2, 6.6, lanes) * nearer * 0.26 * smoothstep(1700.0, 500.0, abs(d.x));
                c = lerp(c, GLOW_ROSE, 0.2 * light(p, float2(FAR.x, 1580.0), float2(1150.0, 400.0)));
                return c;
            }

            // ---------------------------------------------------------------- 3: orbit tunnel

            float3 orbitTunnel(float2 p)
            {
                float2 d = p - FAR;
                float r = length(d);
                float open = laneClear(p);
                float3 c = farLight(p, GLOW_VIOLET, GLOW_BLUE, 0.9);
                c = lerp(c, GLOW_ROSE, 0.2 * light(p, float2(FAR.x, 1580.0), float2(1150.0, 400.0)));

                float id, apart, behind;
                frames(r, TUNNEL_REACH, TUNNEL_SPEED, id, apart, behind);
                float tone = hash(id * 7.3);
                float3 ink = tone < 0.62 ? PERIWINKLE : VIOLET;
                float angle = atan2(d.y, d.x);
                // Each ring turns at its own pace; its light is strongest where its satellite is.
                float at = hash(id * 3.1) * 2.0 * PI + _StageTime * (hash(id * 5.7) - 0.5) * 0.5;
                float along = 0.3 + 0.7 * pow(0.5 + 0.5 * cos(angle - at), 2.0);
                float arrive = smoothstep(300.0, 640.0, r) * smoothstep(2100.0, 1500.0, r);
                float width = 1.1 + r * 0.0016;
                float ring = smoothstep(width + 1.2, width - 0.2, apart);
                // The finer ring inside it, a little further on.
                float innerDepth = TUNNEL_REACH / max(r, 1.0) + _StageTime * TUNNEL_SPEED - id - 0.06;
                float inner = smoothstep(1.6, 0.4, abs(innerDepth) * r * r / TUNNEL_REACH) * 0.4;
                float hidden = 0.3 + 0.7 * open;
                c += ink * (ring + inner) * along * arrive * 0.62 * hidden;

                // The satellite: a point with a halo, riding the ring.
                float ringRadius = TUNNEL_REACH / max(id - _StageTime * TUNNEL_SPEED, 0.2);
                float2 satellite = float2(cos(at), sin(at)) * ringRadius;
                float away = length(d - satellite);
                float size = 2.6 + ringRadius * 0.0026;
                c += lerp(ink, float3(1, 1, 1), 0.6) * (smoothstep(size + 1.0, size - 0.6, away) + 0.5 * exp(-away * away / (size * size * 14.0)))
                    * smoothstep(300.0, 640.0, ringRadius) * smoothstep(2100.0, 1500.0, ringRadius) * laneClear(FAR + satellite);

                float streamTone;
                float streaks = stream(d, 84.0, 0.11, 0.13, 3.0, streamTone);
                c += lerp(brand(streamTone), float3(1, 1, 1), 0.3) * streaks * 0.5 * open;
                return c;
            }

            // ---------------------------------------------------------------- 4: prism corridor

            float3 prismCorridor(float2 p)
            {
                float2 d = p - FAR;
                float open = laneClear(p);
                float3 c = farLight(p, GLOW_VIOLET * 0.8, GLOW_BLUE * 0.8, 0.7);

                // Frames alternate between a square and a diamond; both metrics change by one a pixel.
                float square = max(abs(d.x), abs(d.y) * 1.22);
                float diamond = (abs(d.x) + abs(d.y) * 1.22) * 0.7071;
                float idSquare, apartSquare, behindSquare, idDiamond, apartDiamond, behindDiamond;
                frames(square, CORRIDOR_REACH, CORRIDOR_SPEED, idSquare, apartSquare, behindSquare);
                float diamondDepth = CORRIDOR_REACH / max(diamond, 1.0) + _StageTime * CORRIDOR_SPEED + 0.5;
                idDiamond = floor(diamondDepth + 0.5);
                behindDiamond = diamondDepth - idDiamond;
                apartDiamond = abs(behindDiamond) * diamond * diamond / CORRIDOR_REACH;

                float turn = atan2(d.y, d.x) / (2.0 * PI);
                float arriveSquare = smoothstep(300.0, 640.0, square) * smoothstep(2000.0, 1450.0, square);
                float arriveDiamond = smoothstep(300.0, 640.0, diamond) * smoothstep(2000.0, 1450.0, diamond);
                float hidden = 0.3 + 0.7 * open;

                // The pane behind each square frame: a faint sheet that the prism crosses as the frame comes by.
                float pane = smoothstep(0.0, 0.03, behindSquare) * smoothstep(0.36, 0.0, behindSquare);
                float3 sheen = prism(turn * 2.0 + idSquare * 0.21 + _StageTime * 0.11);
                c += sheen * pane * 0.085 * arriveSquare * hidden;

                float width = 1.2 + square * 0.0016;
                float frame = smoothstep(width + 1.2, width - 0.2, apartSquare);
                c += lerp(sheen, float3(1, 1, 1), 0.25) * frame * 0.7 * arriveSquare * hidden;

                float3 tint = prism(turn * 2.0 + idDiamond * 0.37 - _StageTime * 0.07 + 0.5);
                float lean = 1.0 + diamond * 0.0012;
                c += lerp(tint, float3(1, 1, 1), 0.15) * smoothstep(lean + 1.2, lean - 0.2, apartDiamond) * 0.42 * arriveDiamond * hidden;

                // A badge's diamond on each corner of the diamond frames, where they cross the level of the far end.
                float cornerRadius = CORRIDOR_REACH / max(idDiamond - _StageTime * CORRIDOR_SPEED - 0.5, 0.2) / 0.7071;
                float2 corner = float2(sign(d.x) * cornerRadius, 0.0);
                float gem = abs(d.x - corner.x) + abs(d.y - corner.y);
                float gemSize = 5.0 + cornerRadius * 0.006;
                c += float3(1, 1, 1) * smoothstep(gemSize + 1.2, gemSize - 0.4, gem) * smoothstep(320.0, 660.0, cornerRadius) * smoothstep(2000.0, 1500.0, cornerRadius) * 0.85;

                float streamTone;
                float streaks = stream(d, 70.0, 0.14, 0.16, 4.0, streamTone);
                c += prism(streamTone) * streaks * 0.42 * open;
                c = lerp(c, GLOW_ROSE, 0.16 * light(p, float2(FAR.x, 1580.0), float2(1150.0, 400.0)));
                return c;
            }

            float3 calm(float3 c, float kept) { return GROUND + (c - GROUND) * kept; }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 p = float2(i.uv.x, 1.0 - i.uv.y) * 2048.0;
                float3 c;
                if (_StageMode < 1.5) c = deepSpace(p);
                else if (_StageMode < 2.5) c = auroraPlain(p);
                else if (_StageMode < 3.5) c = calm(orbitTunnel(p), TUNNEL_CALM);
                else c = calm(prismCorridor(p), CORRIDOR_CALM);

                // Long dark gradients band on a phone without this.
                c += (hash2(p) + hash2(p + 37.0) - 1.0) / 255.0;
                return fixed4(saturate(c) * i.color.rgb, 1.0);
            }
            ENDCG
        }
    }
}
