using System.Numerics;
using static System.MathF;

namespace BlankLink.Client;

// Native 2x point renderer; no UIElements per particle and no allocations per tick.
internal sealed class UpdatePortrait
{
    internal const int Width=928, Height=736;
    internal const float LongestFlight=.73f;
    const int DepthWidth=Width/4;
    internal const float Scale=Height*.389f;
    const int Count=PortraitSurface.Count;
    readonly PortraitSurface.Sample[] points;
    readonly int[] energy=new int[Width*Height], backdrop=new int[Width*Height];
    readonly int[] glow=new int[DepthWidth*(Height/4)], blur=new int[DepthWidth*(Height/4)];
    readonly float[] depth=new float[DepthWidth*(Height/4)];
    readonly Projected[] projected=new Projected[Count];
    readonly Flight[] paths=new Flight[Count];
    readonly float[] starts=new float[Count];
    readonly bool[] trails=new bool[Count];
    readonly int[] tone=new int[4096];
    internal readonly int[] Pixels=new int[Width*Height];
    internal int Launched { get; private set; }
    internal int Settled { get; private set; }
    internal readonly int[] Incoming=new int[4];
    internal readonly int[] Origins=new int[4];
    internal bool InFlight { get; private set; }
    internal float LastLaunch { get; private set; }=-10;
    internal Vector2 Pointer {get; private set;}=PortraitGaze.EyeLine;
    internal float Influence {get; private set;}
    internal PortraitGaze Gaze=>gaze;
    internal bool Turning {get; private set;}
    PortraitGaze gaze;
    float lastFrame=-1;

    readonly record struct Projected(float X,float Y,float Z,float Brightness);
    readonly record struct Flight(float X,float Y,float Curve,float Duration,float Seed);

    internal UpdatePortrait()
    {
        points=PortraitSurface.Build();
        var random=new Random(4299);
        for(int i=0;i<Count;i++)
        {
            // Each consecutive quartet begins at four different screen edges.
            // Sorting by the destination height must not sort by the source.
            float u=random.NextSingle();
            var origin=(i%4) switch {
                0=>new Vector2(1,u*Height),
                1=>new Vector2(Width-2,u*Height),
                2=>new Vector2(u*Width,1),
                _=>new Vector2(u*Width,Height-2)
            };
            Origins[i%4]++;
            paths[i]=new(origin.X,origin.Y,(random.NextSingle()-.5f)*.56f,
                LongestFlight-.26f*random.NextSingle(),random.NextSingle());
        }
        // Low-light blue steel, silver mids and a long white highlight roll-off.
        for(int i=0;i<tone.Length;i++)
        {
            float l=1-Exp(-i/305f);
            int r=(int)(248*l*(.72f+.28f*l)), g=(int)(247*l*(.85f+.15f*l)), b=(int)(242*Math.Min(1,l*1.18f));
            tone[i]=(r<<16)|(g<<8)|b;
        }
        for(int y=0;y<Height;y++)
        for(int x=0;x<Width;x++)
        {
            float a=x/(float)Width-.5f,b=y/(float)Height-.43f;
            float v=Math.Max(0,1-4*a*a-3.1f*b*b);
            int bloom=(int)(10*v*v*v);
            backdrop[x+y*Width]=0x07090E+(bloom<<16)+((bloom*5/4)<<8)+bloom*2;
        }
    }

    static Vector2 Screen(Vector3 p)
    {
        float k=Scale/(1-.155f*p.Z);
        return PortraitGaze.Centre+new Vector2(p.X*k,-p.Y*k);
    }

    void Project()
    {
        Array.Fill(depth,-5f);
        for(int i=0;i<Count;i++)
        {
            ref readonly var item=ref points[i];
            var p=gaze.Rotate(item.Position,item.Joint,true);
            var n=gaze.Rotate(item.Normal,item.Joint,false);
            float x=p.X,y=p.Y,z=p.Z,nx=n.X,ny=n.Y,nz=n.Z;
            var screen=Screen(p);
            float sx=screen.X,sy=screen.Y;
            float facing=nz-.155f*(nx*x+ny*y+nz*z);
            float rim=1-Math.Min(1,Abs(facing));
            float key=Math.Max(0,-.74f*nx+.59f*ny+.32f*nz);
            float edge=Math.Max(0,.84f*nx+.45f*ny-.3f*nz);
            float reflection=Math.Max(0,-.48f*nx+.47f*ny+.73f*nz);
            float spec=reflection*reflection;
            spec*=spec;spec*=spec;
            float light=65+415*key+317*edge*edge+329*rim*rim*rim+290*spec*spec;
            if(facing<0)light*=Math.Max(.018f,1+facing*6)*.44f;
            float occlusion=1-.46f*Math.Max(0,1-Abs(y+.05f)*3)*Math.Max(0,1-Abs(x)*3.1f);
            light*=item.Weight*occlusion*(.89f+.33f*z);
            projected[i]=new(sx,sy,z,light);
            int tx=(int)sx/4, ty=(int)sy/4;
            if((uint)tx<DepthWidth && (uint)ty<Height/4)
                depth[tx+ty*DepthWidth]=Math.Max(depth[tx+ty*DepthWidth],z);
        }
    }

    void Eyes()
    {
        // A small silver reflection, occluded by the nose on the far side.
        // It is subdued until the fill reaches the eye line.
        var shift=gaze.IrisShift;
        float intensity=.36f+.64f*Math.Clamp((Settled/(float)Count-.665f)*10,0,1);
        for(int side=-1;side<=1;side+=2)
        {
            float visibility=gaze.EyeVisibility(side)*intensity;
            if(visibility<=0)continue;
            var point=PortraitSurface.EyePoint(side*.166f+shift.X,.538f+shift.Y);
            var pose=gaze.Rotate(point,1,true);
            var pixel=Screen(pose);
            int tx=(int)pixel.X/4,ty=(int)pixel.Y/4;
            if((uint)tx>=DepthWidth || (uint)ty>=Height/4)continue;
            float dz=depth[ty*DepthWidth+tx]-pose.Z;
            visibility*=Math.Clamp(1-(dz-.028f)*19,0,1);
            if(visibility<=0)continue;
            // A short, fixed upper lid makes the iris motion readable even
            // when the head has only a few degrees left to turn.
            for(int j=0;j<=16;j++)
            {
                float u=(j-8)/8f;
                var lid=PortraitSurface.EyePoint(side*.166f+u*.077f,
                    .538f+.022f*(1-u*u)+.003f*u*side);
                var edge=Screen(gaze.Rotate(lid,1,true));
                Light(edge.X,edge.Y,(78+165*(1-u*u))*visibility);
            }
            Spark(pixel.X,pixel.Y,1560*visibility);
            for(int j=0;j<24;j++)
            {
                var (sin,cos)=SinCos(Tau*j/24);
                var rim=pose+gaze.Rotate(new(.016f*cos,.013f*sin,-.006f*side*cos),1,false);
                var spot=Screen(rim);
                Light(spot.X,spot.Y,(410+sin*190)*visibility);
            }
        }
    }

    void Light(float x,float y,float power)
    {
        if(power<1 || x<0 || y<0 || x>=Width-1 || y>=Height-1)return;
        int ix=(int)x, iy=(int)y;
        float fx=x-ix,fy=y-iy;
        int j=iy*Width+ix;
        float bottom=fy*power,top=power-bottom;
        energy[j]+=(int)((1-fx)*top);
        energy[j+1]+=(int)(fx*top);
        energy[j+Width]+=(int)((1-fx)*bottom);
        energy[j+Width+1]+=(int)(fx*bottom);
    }
    void Spark(float x,float y,float power)
    {
        Light(x,y,power);
        Light(x+1.23f,y,power*.29f);Light(x-1.23f,y,power*.29f);
        Light(x,y+1.23f,power*.29f);Light(x,y-1.23f,power*.29f);
        if(power<400)return;
        Light(x+2.58f,y,power*.08f);Light(x-2.58f,y,power*.08f);
        Light(x,y+2.58f,power*.08f);Light(x,y-2.58f,power*.08f);
    }
    void Travel(int i,float u,float alpha)
    {
        ref readonly var p=ref projected[i];
        ref readonly var a=ref paths[i];
        float dx=p.X-a.X, dy=p.Y-a.Y;
        // An arced flight from the border, travelling across the image plane,
        // with a shorter trailing glint as the particle decelerates at the skin.
        float v=1-u, approach=v*v*(1+.48f*u);
        float curve=3*approach*(1-approach)*a.Curve;
        float x=p.X-dx*approach+dy*curve, y=p.Y-dy*approach-dx*curve;
        float power=(160+480*a.Seed)*alpha*Math.Min(1,u*9)*Math.Min(1,v*6);
        if (power<3) return;
        float d=v*(1.52f+1.44f*u)*.00215f;
        float tx=d*(-dx+dy*3*(1-2*approach)*a.Curve);
        float ty=d*(-dy-dx*3*(1-2*approach)*a.Curve);
        if (a.Seed>.65f)Spark(x,y,power);
        else Light(x,y,power);
        for(int s=1;s<=7;s++)Light(x+s*tx,y+s*ty,power*(8-s)*.072f);
        Incoming[i%4]++;
    }

    internal void Render(float time, double progress, Vector2? cursor, bool motion, bool waiting=false)
    {
        float dt=lastFrame<0?.035f:Math.Clamp(time-lastFrame,0,.1f);
        lastFrame=time;
        int goal=Math.Clamp((int)(Count*Math.Clamp(progress,0,1)),0,Count);
        if(goal<Launched){Launched=0;Settled=0;}
        if(goal>Launched)
        {
            // Stagger a cache hit as a bottom-to-top wave. The real byte
            // counter is never eased, and even a single burst adds <= 340 ms.
            float span=motion?.34f*(goal-Launched)/Count:0;
            float first=Math.Max(time,LastLaunch);
            // Choose the trails once at launch. A bandwidth change may affect
            // newly arriving groups but cannot remove a streak mid-flight.
            int groups=Math.Clamp((int)(700*(time-LastLaunch)),4,460);
            int stride=Math.Max(1,(goal-Launched+groups-1)/groups);
            for(int i=Launched;i<goal;i++)
            {
                starts[i]=first+span*(i-Launched)/(goal-Launched);
                trails[i]=((i-Launched)/4)%stride==0;
            }
            LastLaunch=first+span;Launched=goal;
        }
        if(!motion)Settled=Launched;
        else while(Settled<Launched && time-starts[Settled]>=LongestFlight)Settled++;
        InFlight=Settled<Launched;
        gaze.Follow(cursor,dt,motion);
        float speed=1-Exp(-dt*21);
        float hover=cursor.HasValue && motion ? 1:0;
        if(cursor.HasValue && motion)Pointer=Influence<.01f?cursor.Value:Vector2.Lerp(Pointer,cursor.Value,speed);
        Influence=motion?Influence+(hover-Influence)*speed:0;
        Turning=gaze.Turning || Abs(Influence-hover)>.001f ||
            (motion && cursor.HasValue && Vector2.DistanceSquared(cursor.Value,Pointer)>.09f);
        Array.Clear(energy);
        Array.Clear(Incoming);
        Project();

        // Only a bounded subset needs a visible trail at once, even on a
        // gigabit connection. Every destination still settles on its own clock.
        for(int i=0;i<Count;i++)
        {
            ref readonly var p=ref projected[i];
            ref readonly var sample=ref points[i];
            float x=p.X,y=p.Y;
            if(x<1 || x>=Width-2 || y<1 || y>=Height-2)continue;
            float formed=i<Launched?1:0;
            float heat=0;
            if(i>=Settled && i<Launched)
            {
                float u=(time-starts[i])/paths[i].Duration;
                if(u<1 && trails[i])Travel(i,u,1);
                formed=Math.Clamp((u-.73f)*3.71f,0,1);
                heat=Math.Min(1,Math.Max(0,1.31f-u)*3.2f)*formed;
            }
            float delta=depth[(int)x/4+(int)y/4*DepthWidth]-p.Z;
            float visibility=delta>.062f ? Math.Max(.024f,1-(delta-.062f)*9) : 1;
            float light=p.Brightness*visibility;
            float ghost=(sample.Noise>.43f?.079f:.016f)*(1+.56f*sample.Joint);
            float strength=light*(ghost+(1-ghost)*formed+.71f*heat);
            if(Influence>.003f)
            {
                float dx=x-Pointer.X,dy=y-Pointer.Y;
                float field=Math.Max(0,1-(dx*dx+dy*dy)/12996f);
                field=field*field*Influence;
                float movement=(.42f-.32f*sample.Joint)*field;
                x+=dx*movement; y+=dy*movement;
                strength*=1+field*1.72f;
            }
            if(sample.Noise>.912f || heat>.82f && sample.Noise>.70f)
                Spark(x,y,strength*1.38f);
            else Light(x,y,strength);
        }
        if(motion && waiting)
        {
            for(int j=0;j<152;j++)
            {
                float u=(time*.57f+paths[j].Seed)%1f;
                Travel((j*193)%Count,u,.33f);
            }
        }
        Eyes();
        Composite();
    }

    void Composite()
    {
        // A low-resolution diffuse pass gives nearby grains a shared reflected
        // light. The sharp lobe is kept separate so the points stay distinct.
        const int W=DepthWidth, H=Height/4;
        for(int y=0;y<H;y++)
        for(int x=0;x<W;x++)
        {
            int offset=4*(x+y*Width),sum=0;
            for(int j=offset;j<offset+Width*4;j+=Width)
                sum+=energy[j]+energy[j+1]+energy[j+2]+energy[j+3];
            glow[y*W+x]=sum>>4;
        }
        for(int i=W+1;i<blur.Length-W-1;i++)
        {
            int sum=glow[i]*4+2*(glow[i-1]+glow[i+1]+glow[i-W]+glow[i+W])
                +glow[i-1-W]+glow[i+1-W]+glow[i-1+W]+glow[i+1+W];
            blur[i]=sum>>4;
        }
        for(int y=0;y<Height;y++)
        {
            int i=y*Width;
            int row=Math.Clamp((y-2)>>2,0,H-2)*W,v=(y-2)&3;
            int l=0;
            Pixels[i]=Pixels[i+1]=Pixels[i+Width-2]=Pixels[i+Width-1]=0x07090E;
            for(int x=0;x<W-1;x++)
            {
                int j=row+x;
                int r=blur[j+1]*(4-v)+blur[j+W+1]*v;
                int at=i+4*x+2;
                Paint(at,4*l);Paint(at+1,3*l+r);Paint(at+2,2*(l+r));Paint(at+3,l+3*r);
                l=r;
            }
        }
    }
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    void Paint(int i,int diffuse)
    {
        int value=tone[Math.Min(energy[i]+(diffuse>>4),tone.Length-1)];
        int r=Math.Min(255,(value>>16)+(backdrop[i]>>16));
        int g=Math.Min(255,((value>>8)&255)+((backdrop[i]>>8)&255));
        int b=Math.Min(255,(value&255)+(backdrop[i]&255));
        Pixels[i]=(r<<16)|(g<<8)|b;
    }
}
