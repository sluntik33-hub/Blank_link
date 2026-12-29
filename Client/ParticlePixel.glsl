#version 120
varying float vAlpha;
varying vec3 vColor;
void main() {
  float d=length(gl_PointCoord-0.5);
  float a=(1.0-smoothstep(0.25,0.5,d))*vAlpha;
  gl_FragColor=vec4(vColor*a,a);
}
