#ifndef PCS_LITHOLE_INCLUDED
#define PCS_LITHOLE_INCLUDED

// Lubang tembus pandang untuk shader PCShaders, memakai rumus yang sama
// dengan shader Lithole (Custom/URP/Cone Hole Point Light).
//
// Berbeda dengan Lithole, data lubang di sini TIDAK dikirim lewat
// MaterialPropertyBlock. Objek Windhaven di-static-batch dan memakai
// lightmap, dan MaterialPropertyBlock pada renderer seperti itu membuat
// lightmap terbaca salah sehingga objek tampak kena bayangan permanen.
//
// Sebagai gantinya:
// - Bentuk lubang dikirim sebagai variabel global (Shader.SetGlobal*).
// - Renderer yang boleh dilubangi ditandai lewat Renderer.SetShaderUserValue,
//   yang dibaca di sini sebagai unity_RendererUserValue.
// Keduanya diatur CameraObstacleConeFade. Renderer yang tidak ditandai
// tidak pernah dilubangi, jadi tampilan bawaan tidak berubah.

float4 _LitHoleConeStart;
float4 _LitHoleConeEnd;
float _LitHoleConeStartRadius;
float _LitHoleConeEndRadius;
float _LitHoleConeSoftness;

float4 _LitHoleSphereCenter;
float _LitHoleSphereRadius;
float4 _LitHoleSphereScale;
float _LitHoleSphereSoftness;

// Harus sama dengan CameraObstacleConeFade.PCSLitHoleUserBit.
#define PCS_LITHOLE_USER_BIT (1u << 16)

half PCSLitHoleConeAlpha(float3 positionWS)
{
    if (_LitHoleConeStartRadius <= 0.0001 && _LitHoleConeEndRadius <= 0.0001)
    {
        return 1.0h;
    }

    float3 startPos = _LitHoleConeStart.xyz;
    float3 endPos = _LitHoleConeEnd.xyz;

    float3 axis = endPos - startPos;
    float axisLengthSqr = dot(axis, axis);

    if (axisLengthSqr <= 0.0001)
    {
        return 1.0h;
    }

    float t = saturate(dot(positionWS - startPos, axis) / axisLengthSqr);

    float3 closestPoint = startPos + axis * t;

    float coneRadius = lerp(_LitHoleConeStartRadius, _LitHoleConeEndRadius, t);
    float distanceToAxis = distance(positionWS, closestPoint);

    float softness = max(_LitHoleConeSoftness, 0.0001);
    float innerRadius = max(coneRadius - softness, 0.0);

    return smoothstep(innerRadius, coneRadius, distanceToAxis);
}

half PCSLitHoleSphereAlpha(float3 positionWS)
{
    if (_LitHoleSphereRadius <= 0.0001)
    {
        return 1.0h;
    }

    float3 scaleValue = max(
        abs(_LitHoleSphereScale.xyz),
        float3(0.0001, 0.0001, 0.0001)
    );

    float3 localPos = (positionWS - _LitHoleSphereCenter.xyz) / scaleValue;
    float distanceToSphere = length(localPos);

    float softness = max(_LitHoleSphereSoftness, 0.0001);
    float innerRadius = max(_LitHoleSphereRadius - softness, 0.0);

    return smoothstep(innerRadius, _LitHoleSphereRadius, distanceToSphere);
}

// Ujung rata: bagian di belakang bidang yang melewati karakter (tegak lurus
// arah kamera ke karakter) tidak ikut dilubangi.
// _LitHoleConeStart.w = 1 menyalakan ujung rata.
// _LitHoleConeEnd.w = geser bidang ke arah kamera, dalam meter.
half PCSLitHoleFlatEndMask(float3 positionWS)
{
    if (_LitHoleConeStart.w < 0.5)
    {
        return 0.0h;
    }

    float3 axis = _LitHoleConeEnd.xyz - _LitHoleConeStart.xyz;
    float axisLength = length(axis);

    if (axisLength <= 0.0001)
    {
        return 0.0h;
    }

    float distancePastEnd =
        dot(positionWS - _LitHoleConeEnd.xyz, axis / axisLength) + _LitHoleConeEnd.w;

    return smoothstep(-0.05, 0.0, distancePastEnd);
}

float PCSLitHoleDither(float2 screenPosition)
{
    return frac(
        52.9829189 *
        frac(0.06711056 * screenPosition.x + 0.00583715 * screenPosition.y)
    );
}

// Dipanggil di awal fragment. Posisi dunia dihitung dari SV_POSITION,
// jadi tidak perlu menambah data baru di vertex output.
void PCSLitHoleClip(float4 positionCS)
{
    if ((unity_RendererUserValue & PCS_LITHOLE_USER_BIT) == 0u)
    {
        return;
    }

    if (
        _LitHoleConeStartRadius <= 0.0001 &&
        _LitHoleConeEndRadius <= 0.0001 &&
        _LitHoleSphereRadius <= 0.0001
    )
    {
        return;
    }

    float2 screenUV = positionCS.xy / _ScaledScreenParams.xy;

    float3 positionWS = ComputeWorldSpacePosition(
        screenUV,
        positionCS.z,
        UNITY_MATRIX_I_VP
    );

    half holeAlpha = max(
        min(
            PCSLitHoleConeAlpha(positionWS),
            PCSLitHoleSphereAlpha(positionWS)
        ),
        PCSLitHoleFlatEndMask(positionWS)
    );

    clip(holeAlpha - PCSLitHoleDither(positionCS.xy));
}

#endif
