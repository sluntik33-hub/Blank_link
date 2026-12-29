#version 120
#define PRINT
#include BELT
uniform sampler2D uSurf;
const float uRelief=1.0;
const float uBeltShadow=0.85;
const vec3 cameraPosition=vec3(0.,0.,camera);
const float PI = 3.14159265;
vec4 surf(vec3 d) {
  vec2 uv = vec2(atan(d.z, d.x) / (2.0 * PI) + 0.5, asin(clamp(d.y, -1.0, 1.0)) / PI + 0.5);
  vec4 x=texture2D(uSurf,uv); x.r=(x.r-0.5)*0.25; return x;
}
void main() {
  vec2 p=(gl_FragCoord.xy-0.5*uScreen.xy)*vec2(1.,-1.)/uScreen.z;
  vec3 ray=normalize(vec3(p,-camera));
  float b=dot(cameraPosition,ray);
  float dd=1.0+b*b-camera*camera;
  if(dd<=0.0)discard;
  vec3 vWorld=cameraPosition+ray*(-b-sqrt(dd));
  gl_FragDepth=0.5-0.095*vWorld.z;
  float c=cos(uTime*0.018),s=sin(uTime*0.018);
  mat3 uRot=mat3(c,0.,-s,0.,1.,0.,s,0.,c);
  vec3 vObj=vWorld*uRot;
  vec3 uBeltN=uAxisY;
  vec3 d = normalize(vObj);
  vec3 a = abs(d.y) < 0.9 ? vec3(0.0, 1.0, 0.0) : vec3(1.0, 0.0, 0.0);
  vec3 t1 = normalize(cross(a, d));
  vec3 t2 = cross(d, t1);
  float e = 0.0024;
  vec4 s0 = surf(d);
  float h1 = surf(normalize(d + t1 * e)).r;
  float h2 = surf(normalize(d + t2 * e)).r;
  vec3 g = ((h1 - s0.r) * t1 + (h2 - s0.r) * t2) / e;
  mat3 M = uRot;
  vec3 n = normalize(M * normalize(d - uRelief * g));
  vec3 ng = normalize(M * d);
  vec3 V = normalize(cameraPosition - vWorld);
  float cosi = max(dot(n, uLight), 0.0);
  float cosg = dot(ng, uLight);
  cosi *= smoothstep(-0.06, 0.16, cosg);
  float coso = max(dot(ng, V), 0.0);
  float ls = 2.0 * cosi / (cosi + coso + 0.05);
  float lit = mix(cosi, 0.5 * ls, 0.3);
  float shade = 1.0;
  float den = dot(uLight, uBeltN);
  if (abs(den) > 1e-3) {
    float t = -dot(vWorld, uBeltN) / den;
    if (t > 0.0) {
      vec3 q = vWorld + uLight * t;
      float rr = length(q);
      float grit = 0.55 + 0.45 * noise3(q * 9.0);
      shade = 1.0 - uBeltShadow * beltDensity(rr) * grit;
    }
  }
  float albedo = s0.g;
  float lum = albedo * (1.45 * lit * shade + 0.012);
  gl_FragColor=grain(lum);
}
