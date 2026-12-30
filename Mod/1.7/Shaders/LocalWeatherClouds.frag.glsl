#version 450
// SPDX-License-Identifier: GPL-3.0-or-later
// Clouds on the world map. The game's own lit map shader drops everything less than a tenth solid,
// which cuts a hard line around every cloud. This one keeps the thinnest edge.

layout(location = 0) in vec4 vColor;
layout(location = 1) in vec2 vUv;
layout(location = 2) in vec3 vWorldPos;

layout(location = 0) out vec4 outColor;

layout(set = 0, binding = 1) uniform FragmentUniforms
{
    vec4 SunDir;
    mat4 WorldToCamera;
    mat4 ViewProj;
} uFragment;

layout(set = 2, binding = 0) uniform MaterialUniforms
{
    vec4 _Color;      // @color @default = vec4(1.0, 1.0, 1.0, 1.0)
    vec4 _MainTex_ST; // @default = vec4(0.0, 0.0, 1.0, 1.0)
} uMaterial;

layout(set = 2, binding = 1) uniform sampler2D _MainTex;

// The same night as the ground below.
const vec3 Night = vec3(0.482, 0.603, 0.682);

void main()
{
    vec4 cloud = texture(_MainTex, vUv * uMaterial._MainTex_ST.zw + uMaterial._MainTex_ST.xy) * vColor * uMaterial._Color;
    float day = 1.0;
    if (dot(uFragment.SunDir.xyz, uFragment.SunDir.xyz) > 1e-6)
        day = smoothstep(-0.12, 0.12, -dot(normalize(vWorldPos), normalize(uFragment.SunDir.xyz)));
    outColor = vec4(cloud.rgb * mix(Night, vec3(1.0), day), cloud.a);
}
