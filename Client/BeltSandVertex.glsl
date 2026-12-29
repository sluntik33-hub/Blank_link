#version 120
#include BELT
attribute vec4 aOrbit;
attribute float aTone;
uniform vec3 uHit;
uniform float uAge;
varying float vLum;
void main() {
  if(aTone<0.) {
    gl_Position=vec4(aOrbit.xy,0.99,1.);
    gl_PointSize=aOrbit.w;
    vLum=-aTone*0.5;
    return;
  }
  float r=aOrbit.x, phase=aOrbit.y+uTime*uOmega*pow(r,-1.5);
  vec3 world=mat3(uAxisX,uAxisY,uAxisZ)*vec3(cos(phase)*r,aOrbit.z,-sin(phase)*r);
  float px=aOrbit.w*uScreen.z*camera/(camera-world.z);
  vLum=aTone*planetShadow(world)*min(px*px,1.);
  if(uAge<1.6 && aTone>0.996) {
    vec3 dir=normalize(vec3(cos(phase),sin(phase),r-1.6));
    world=uHit+dir*(uAge*(0.6+abs(aOrbit.z)*7.0));
    world.y-=uAge*uAge*0.6;
    px=2.2;
    vLum=1.-smoothstep(0.,1.6,uAge);
  }
  gl_PointSize=max(px,1.);
  gl_Position=project(world);
}
