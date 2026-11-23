// CRT effect for the URP Full Screen Pass Renderer Feature (Unity 6).
// Applies curvature, scanlines, RGB mask, vignette and flicker to the frame.
Shader "Custom/CRTFullscreen"
{
    Properties
    {
        _Curvature ("Curvature", Range(0, 0.5)) = 0.15
        _ScanlineCount ("Scanline Count", Float) = 240
        _ScanlineIntensity ("Scanline Intensity", Range(0, 1)) = 0.4
        _MaskIntensity ("RGB Mask Intensity", Range(0, 1)) = 0.15
        _VignetteIntensity ("Vignette Intensity", Range(0, 1)) = 0.4
        _FlickerIntensity ("Flicker Intensity", Range(0, 0.1)) = 0.015
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }

        ZWrite Off
        Cull Off
        ZTest Always

        Pass
        {
            Name "CRT"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float _Curvature;
            float _ScanlineCount;
            float _ScanlineIntensity;
            float _MaskIntensity;
            float _VignetteIntensity;
            float _FlickerIntensity;

            float4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                // Barrel distortion: push pixels outward, more strongly near the corners
                float2 centered = input.texcoord * 2.0 - 1.0;
                centered += centered * (centered.yx * centered.yx) * _Curvature;
                float2 curvedUv = centered * 0.5 + 0.5;

                // 1 inside the curved screen, 0 outside (black border)
                float inside = step(0.0, curvedUv.x) * step(curvedUv.x, 1.0)
                             * step(0.0, curvedUv.y) * step(curvedUv.y, 1.0);

                float3 color = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, curvedUv).rgb;

                // Scanlines: darken alternating horizontal lines
                float scan = 0.5 + 0.5 * sin(curvedUv.y * _ScanlineCount * 6.28318);
                color *= lerp(1.0, scan, _ScanlineIntensity);

                // Simple RGB phosphor mask: each pixel column favors one channel
                float phase = fmod(floor(curvedUv.x * _ScanlineCount * 1.5), 3.0);
                float3 mask = float3(phase == 0.0, phase == 1.0, phase == 2.0) * 0.6 + 0.7;
                color *= lerp(float3(1.0, 1.0, 1.0), mask, _MaskIntensity);

                // Vignette: darker corners
                float2 v = curvedUv * 2.0 - 1.0;
                color *= saturate(1.0 - dot(v, v) * _VignetteIntensity);

                // Flicker: small brightness variation over time
                color *= 1.0 + _FlickerIntensity * sin(_Time.y * 60.0);

                return float4(color * inside, 1.0);
            }
            ENDHLSL
        }
    }
}
