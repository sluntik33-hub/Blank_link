// Adapted for a transparent WPF surface from Asteroid Belt Planet.
const vec3 uLight=vec3(-0.74408,0.62435,0.23745);
const float uIn=1.22;
const float uOut=2.45;
const float uOmega=0.24;
const float camera=9.8;
uniform float uTime;
uniform vec3 uScreen;
uniform vec3 uAxisX, uAxisY, uAxisZ;
uniform vec3 uWest, uEast;
float hash13(vec3 p3) {
  p3 = fract(p3 * 0.1031);
  p3 += dot(p3, p3.zyx + 31.32);
  return fract((p3.x + p3.y) * p3.z);
}
float noise3(vec3 p) {
  vec3 i = floor(p), f = fract(p);
  vec3 u = f * f * (3.0 - 2.0 * f);
  float a = mix(mix(hash13(i), hash13(i + vec3(1, 0, 0)), u.x), mix(hash13(i + vec3(0, 1, 0)), hash13(i + vec3(1, 1, 0)), u.x), u.y);
  float b = mix(mix(hash13(i + vec3(0, 0, 1)), hash13(i + vec3(1, 0, 1)), u.x), mix(hash13(i + vec3(0, 1, 1)), hash13(i + vec3(1, 1, 1)), u.x), u.y);
  return mix(a, b, u.z);
}
float beltDensity(float r) {
  float t = (r - uIn) / (uOut - uIn);
  if (t < 0.0 || t > 1.0) return 0.0;
  float e = smoothstep(0.0, 0.12, t) * (1.0 - smoothstep(0.72, 1.0, t));
  e *= 1.0 - 0.45 * exp(-pow(abs(t - 0.38) / 0.035, 2.0));
  e *= 1.0 - 0.3 * exp(-pow(abs(t - 0.63) / 0.02, 2.0));
  return e;
}
float planetShadow(vec3 p) {
  float b = dot(p, uLight);
  if (b > 0.0) return 1.0;
  float d = sqrt(max(dot(p, p) - b * b, 0.0));
  return smoothstep(0.96, 1.04, d);
}
vec4 project(vec3 p) {
  vec2 xy=p.xy*camera/max(0.1,camera-p.z);
  return vec4(xy*vec2(2.0,-2.0)*uScreen.z/uScreen.xy,clamp(-p.z*0.19,-0.97,0.97),1.0);
}
#ifdef PRINT
float hash12(vec2 p) {
  vec3 p3 = fract(vec3(p.xyx) * 0.1031);
  p3 += dot(p3, p3.yzx + 33.33);
  return fract((p3.x + p3.y) * p3.z);
}
float ign(vec2 p) { return fract(52.9829189 * fract(dot(p, vec2(0.06711056, 0.00583715)))); }
vec4 grain(float lum) {
  vec2 cell=floor(gl_FragCoord.xy);
  float l=pow(clamp(1.0-exp(-lum*2.6),0.0,1.0),1.2);
  float thr=mix(ign(cell),hash12(cell),0.45);
  float a=mix(l,clamp(floor(l*3.0+thr)/3.0,0.0,1.0),0.84);
  vec2 xy=gl_FragCoord.xy/uScreen.xy;
  vec3 tone=mix(uWest,uEast,smoothstep(0.16,0.89,xy.x*0.8+xy.y*0.2));
  return vec4(tone*a,a);
}
#endif
