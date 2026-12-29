#version 120
#include BELT
attribute vec3 position,normal;
attribute float aId;
uniform vec3 uLoose,uPick;
uniform float uHighlight;
varying float vHighlight;
attribute vec4 aOrbit;
attribute vec4 aSpin;
attribute vec4 aShape;
varying vec3 vWorld;
varying vec3 vNormal;
varying vec3 vLocal;
varying float vTone;
varying float vSize;
mat3 axisAngle(vec3 a, float t) {
  float c = cos(t), s = sin(t), k = 1.0 - c;
  return mat3(
    c + a.x * a.x * k, a.y * a.x * k + a.z * s, a.z * a.x * k - a.y * s,
    a.x * a.y * k - a.z * s, c + a.y * a.y * k, a.z * a.y * k + a.x * s,
    a.x * a.z * k + a.y * s, a.y * a.z * k - a.x * s, c + a.z * a.z * k);
}
void main() {
  float r = aOrbit.x;
  float ang = aOrbit.y + uTime * uOmega * pow(r, -1.5);
  vec3 c = vec3(cos(ang) * r, aOrbit.z, -sin(ang) * r);
  bool picked=abs(aId-uPick.x)<0.2;
  bool freeRock=picked && uPick.y<0.;
  vHighlight=freeRock?0.65:1.-step(0.25,abs(aId-uHighlight));
  float size=aOrbit.w*(picked && !freeRock?uPick.y:1.);
  size*=freeRock?1.18:1.+vHighlight*0.095;
  mat3 R=axisAngle(normalize(aSpin.xyz),aSpin.w*uTime+aOrbit.y*7.0+(freeRock?uPick.z:0.));
  mat3 basis=mat3(uAxisX,uAxisY,uAxisZ);
  vec3 lp=R*(position*aShape.xyz)*size;
  vWorld=(freeRock?uLoose:basis*c)+basis*lp;
  vNormal=normalize(basis*R*(normal/aShape.xyz));
  vLocal=position*aShape.xyz*2.2+aOrbit.y*13.;
  vTone=aShape.w;
  vSize=size;
  gl_Position=project(vWorld);
}
