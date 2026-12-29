#version 120
#define PRINT
#include BELT
varying vec3 vWorld;
varying vec3 vNormal;
varying vec3 vLocal;
varying float vTone;
varying float vSize;
varying float vHighlight;
void main() {
  vec3 n = normalize(vNormal);
  float h = (noise3(vLocal * 3.0) * 0.6 + noise3(vLocal * 8.0) * 0.4) * vSize * 0.14;
  vec3 dpx = dFdx(vWorld), dpy = dFdy(vWorld);
  vec3 r1 = cross(dpy, n), r2 = cross(n, dpx);
  float det = dot(dpx, r1);
  vec3 grad = sign(det) * (dFdx(h) * r1 + dFdy(h) * r2);
  if(abs(det)>0.000000001) n = normalize(abs(det)*n-grad);
  float ndl = dot(n, uLight);
  float sun = planetShadow(vWorld);
  float lit = max(ndl, 0.0) * sun;
  vec3 toPlanet = normalize(-vWorld);
  float shine = max(dot(n, toPlanet), 0.0) * max(dot(-toPlanet, uLight), 0.0) * 0.06;
  float lum = vTone * (1.7 * lit + 0.02 + shine);
  float rim=1.-abs(n.z);
  gl_FragColor=grain(lum+vHighlight*(0.14+rim*rim*0.6));
}
