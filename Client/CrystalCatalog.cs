namespace BlankLink.Client;

// Shared between the offline ray tracer, hit testing and the growth pivots.
internal readonly record struct CrystalSpec(int X,int Y,int Length,int Width,int Yaw,float Twist,int Tint)
{
    internal int Radius => (int)Math.Ceiling((Length+Width)*.53)+2;
    internal static readonly CrystalSpec[] Far=[
        new(-114,-70,135,53,-148,.78f,1),new(-97,87,164,45,128,.87f,2),
            new(132,-72,160,91,-37,.24f,1),new(100,77,135,73,55,.07f,1),
            new(-195,43,149,58,158,.54f,2),new(185,25,156,56,14,.32f,0),
            new(-49,-99,138,39,-98,.41f,2),new(30,115,130,38,77,.53f,0)
    ];
    internal static readonly CrystalSpec[] Near=[
        new(-152,1,125,70,-155,.245f,2),new(-121,86,121,62,151,.15f,1),
            new(162,-28,166,63,-29,.76f,0),new(119,87,156,46,34,.249f,1),
            new(76,-110,152,46,-64,.7f,0),
            new(-221,-80,53,27,-129,.76f,1),new(-253,103,42,18,-35,.75f,2),
            new(239,71,55,29,53,.28f,0),new(240,-125,32,14,-47,.48f,1),
            new(-137,-157,33,20,7,.2f,0),new(-41,160,38,23,123,.36f,0)
    ];
    internal static readonly CrystalSpec[] All=[..Far,..Near];
}
