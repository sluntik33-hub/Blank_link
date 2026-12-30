using System.Numerics;
using static System.MathF;

namespace BlankLink.Client;

// Angles in radians. A positive yaw looks to the right, a positive pitch down.
// The eyes acquire the target first and the slower neck follows without drift.
internal struct PortraitGaze
{
    const float Pivot=.34f;
    internal static readonly Vector2 Centre=new(UpdatePortrait.Width*.5f,UpdatePortrait.Height*.5f+27);
    internal static readonly Vector2 EyeLine=Centre-new Vector2(0,.54f*UpdatePortrait.Scale/(1-.155f*.33f));
    internal Vector2 Head { get; private set; }
    internal Vector2 Eyes { get; private set; }
    internal bool Turning { get; private set; }
    float sn,cs,sp,cp;

    internal void Follow(Vector2? cursor,float dt,bool motion)
    {
        var aim=Vector2.Zero;
        if(cursor.HasValue && motion)
        {
            var delta=cursor.Value-EyeLine;
            const float distance=238;
            float horizontal=Atan2(delta.X,distance);
            float vertical=Atan2(delta.Y,Sqrt(distance*distance+delta.X*delta.X));
            aim=new(Math.Clamp(horizontal,-1.30f,1.30f),.65f*Tanh(vertical/.65f));
        }
        var desired=aim*new Vector2(.84f,.82f);
        // A stopped transfer may leave a long gap between painted frames.
        // That idle time is not part of the cursor's next movement.
        if(!Turning)dt=Min(dt,1f/30);
        Eyes=motion?Vector2.Lerp(Eyes,aim,1-Exp(-30*dt)):Vector2.Zero;
        Head=motion?Vector2.Lerp(Head,desired,1-Exp(-12*dt)):Vector2.Zero;
        Turning=Vector2.DistanceSquared(Head,desired)>1e-7f || Vector2.DistanceSquared(Eyes,aim)>1e-7f;
        if(!Turning){Eyes=aim;Head=desired;}
        (sn,cs)=SinCos(Head.X);
        (sp,cp)=SinCos(Head.Y);
    }

    // Rigid skull and jaw, smooth connection through the neck to stationary shoulders.
    // Applying pitch before yaw keeps diagonal glances from rolling the head.
    internal readonly Vector3 Rotate(Vector3 v,float weight,bool position)
    {
        float origin=position?Pivot:0;
        float y=v.Y-origin,z=v.Z*cp+y*sp;
        var rotated=new Vector3(v.X*cs+z*sn,y*cp-v.Z*sp+origin,z*cs-v.X*sn);
        return weight==1?rotated:Vector3.Lerp(v,rotated,weight);
    }

    internal readonly Vector2 IrisShift =>new(.044f*Tanh(4.3f*(Eyes.X-Head.X)),
                                              -.019f*Tanh(6.5f*(Eyes.Y-Head.Y)));

    internal readonly float EyeVisibility(int side) =>
        Math.Clamp((cs*cp-.43f*sn*side-.12f)/.48f,0,1);
}
