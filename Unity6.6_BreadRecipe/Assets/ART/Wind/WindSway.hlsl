#ifndef BREAD_WIND_SWAY_INCLUDED
#define BREAD_WIND_SWAY_INCLUDED

// Village wind, set for every WindLit material by the scene object "바람" (WindSettings.cs).
// xyz = direction (flat, normalised), w = overall strength (0 = still).
float4 _BreadWind;
float _BreadWindSpeed;

// Sways a vertex with the wind. The bend grows with the square of the height above the object's pivot, so a
// grass tuft or flower sits still at the root and moves at the tips, and a tree's crown rocks around the trunk.
// Waves roll across the village (neighbouring plants lean together), with a small per-vertex flutter on top.
float3 WindSwayOS(float3 positionOS)
{
    float strength = _BreadWind.w;
    if (strength <= 0) return positionOS;

    float3 positionWS = TransformObjectToWorld(positionOS);
    float3 pivotWS = TransformObjectToWorld(float3(0, 0, 0));
    float height = max(0, positionWS.y - pivotWS.y);

    float3 dir = _BreadWind.xyz;
    float t = _TimeParameters.x * _BreadWindSpeed;
    // A slow gust that travels along the wind, and a sway whose phase depends on where the plant stands.
    float along = dot(pivotWS.xz, dir.xz);
    float gust = sin(t * .35 - along * .09) * .5 + .5;
    float phase = dot(pivotWS.xz, float2(.37, .23));
    float sway = sin(t * 1.3 + phase - along * .4) * .6 + sin(t * 2.9 + phase * 1.7) * .25;
    float lean = (gust * .7 + .3) * (sway + .6 * gust);

    float3 offset = dir * (_WindBend * height * height * lean);
    // The side-to-side part keeps plants from only rocking back and forth on one line.
    float3 side = float3(-dir.z, 0, dir.x);
    offset += side * (_WindBend * height * height * .3 * sin(t * 1.7 + phase * 2.3));
    float3 p = positionWS * 3.1;
    offset += sin(t * 7 + p.x + p.y * 1.3 + p.z * .7) * _WindFlutter * min(height, 1) * float3(.6, .4, .5) * (1 + gust);

    offset *= strength;
    // Keep the length roughly the same: what leans over drops a little.
    offset.y -= dot(offset.xz, offset.xz) / max(height, .1) * .5;
    return TransformWorldToObject(positionWS + offset);
}

#endif
