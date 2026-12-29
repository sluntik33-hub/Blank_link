#version 120
#include BELT
varying float vLum;
void main() {
  float a=clamp(vLum,0.,1.)*(1.-smoothstep(0.2,0.5,length(gl_PointCoord-0.5)));
  vec2 p=gl_FragCoord.xy/uScreen.xy;
  a*=smoothstep(0.0,0.055,min(min(p.x,p.y),min(1.-p.x,1.-p.y)));
  vec3 t=mix(uWest,uEast,smoothstep(.15,.83,p.x));
  gl_FragColor=vec4(t*a,a);
}
