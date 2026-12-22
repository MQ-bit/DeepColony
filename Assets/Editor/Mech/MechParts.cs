using UnityEngine;
using static MechPalette;

// 메카의 부위별 모양. 로컬 +Z가 정면이다
public static class MechParts
{
    public static void Cabin(MeshPart body,MeshPart head,int kind)
    {
        body.Y(Steel,0,0.21f,0,0.28f,0.32f,0.27f);
        body.Box(Blue,P(0,0,0),1.09f,0.74f,0.87f,0.19f);
        body.Box(Ivory,P(0,0.04f,0.39f),0.91f,0.5f,0.26f,0.115f,R(-12));
        body.Box(Ink,P(0,0.015f,0.54f),0.51f,0.24f,0.06f,0.05f);
        for(int i=-1;i<=1;i++)body.Box(i==0?Led:Steel,P(0.13f*i,0.02f,0.577f),0.073f,0.145f,0.024f,0.01f,R(0,0,-22));
        body.Box(Ink,P(0,-0.25f,0.36f),0.69f,0.15f,0.24f,0.04f);
        body.Box(Steel,P(0,0.07f,-0.49f),0.77f,0.57f,0.4f,0.08f);
        for(int i=0;i<4;i++)body.Box(Black,P(0,-0.09f+i*0.11f,-0.705f),0.54f,0.051f,0.04f);
        head.Box(Ivory,P(0,0,0),1.12f,0.72f,0.91f,0.205f);
        head.Box(Blue,P(0,0.18f,-0.03f),1.19f,0.53f,0.94f,0.18f);
        head.Box(Ivory,P(0,0.36f,-0.032f),0.85f,0.23f,0.82f,0.11f);
        head.Box(kind==2?Heat:Blue,P(0,0.433f,-0.03f),0.245f,0.12f,0.88f,0.034f);
        head.Box(Ink,P(0,-0.028f,0.425f),1.045f,0.425f,0.22f,0.118f);
        head.Box(Glass,P(0,-0.021f,0.535f),0.93f,0.34f,0.055f,0.103f);
        head.Box(Blue,P(0,0.207f,0.461f),1.19f,0.105f,0.37f,0.041f,R(6));
        head.Box(Ivory,P(0,-0.274f,0.41f),0.66f,0.15f,0.24f,0.059f);
        foreach(int s in Sides)
        {
            head.Z(Black,s*0.24f,-0.014f,0.54f,0.05f,0.161f);
            head.Z(kind==2?Gold:Led,s*0.24f,-0.014f,0.59f,0.021f,0.108f,0.091f,12);
            head.Z(MechPalette.Light,s*0.24f-0.02f,0.025f,0.61f,0.013f,0.033f);
            head.Tube(Steel,P(0.48f*s,0,0),P(0.66f*s,0,0),0.224f);
            head.Tube(Ivory,P(0.66f*s,0,0),P(0.71f*s,0,0),0.17f);
            head.Tube(Blue,P(0.71f*s,0,0),P(0.72f*s,0,0),0.092f);
            body.Tube(Ink,P(s*0.34f,0.12f,0),P(s*0.92f,0.12f,0),0.23f);
        }
        if(kind==0)
        {
            head.Tube(Ink,P(-0.6f,0.06f,-0.1f),P(-0.68f,0.68f,-0.16f),0.036f,0.021f);
            head.Y(Gold,-0.68f,0.65f,-0.16f,0.08f,0.04f);
        }
    }

    public static void Leg(MeshPart leg,int side,bool spider)
    {
        int s=side;
        leg.Box(Ink,P(0,0.12f,0.07f),0.46f,0.22f,0.78f,0.07f);
        leg.Box(Blue,P(0,0.23f,0.19f),0.48f,0.25f,0.55f,0.088f,R(10));
        leg.Box(Steel,P(0,0.13f,-0.27f),0.37f,0.24f,0.24f,0.046f);
        for(int i=-1;i<=1;i++)leg.Box(Edge,P(0.132f*i,0.106f,0.443f),0.072f,0.11f,0.04f);
        var knee=P(0.04f*s,0.65f,-0.16f);
        leg.Tube(Ink,P(0,0.21f,0.1f),knee,0.17f,0.145f);
        leg.Box(Ivory,P(0,0.44f,0.103f),0.355f,0.45f,0.24f,0.063f,R(-23));
        leg.Tube(Steel,knee-Vector3.right*0.216f,knee+Vector3.right*0.216f,0.19f);
        leg.Tube(Gold,knee+Vector3.right*s*0.216f,knee+Vector3.right*s*0.239f,0.089f);
        var hip=spider?Quaternion.Inverse(leg.t.localRotation)*(P(s*0.31f,0.99f,0)-leg.t.localPosition):P(-s*0.105f,0.99f,0.02f);
        leg.Tube(Blue,knee,hip,0.19f,0.222f,8);
        leg.Tube(Edge,P(s*0.18f,0.29f,-0.08f),knee+P(s*0.16f,0,0),0.047f);
    }

    public static void Rifle(MeshPart gun,int s)
    {
        gun.Box(Ivory,P(0,0.17f,-0.06f),0.56f,0.57f,0.92f,0.115f);
        gun.Box(Blue,P(0,0.37f,-0.06f),0.595f,0.28f,0.9f,0.093f);
        gun.Box(White,P(0,0.513f,0.095f),0.54f,0.019f,0.105f);
        gun.Box(Ink,P(0,0.10f,0.405f),0.35f,0.12f,0.075f,0.023f);
        gun.Box(Led,P(0,0.10f,0.447f),0.21f,0.042f,0.015f);
        gun.Box(Blue,P(0,-0.22f,0.17f),0.56f,0.53f,1.15f,0.085f);
        gun.Tube(Steel,P(s*0.22f,-0.2f,0.10f),P(s*0.43f,-0.2f,0.10f),0.345f);
        gun.Tube(Ink,P(s*0.43f,-0.2f,0.10f),P(s*0.47f,-0.2f,0.10f),0.26f);
        gun.Tube(Edge,P(s*0.47f,-0.2f,0.10f),P(s*0.485f,-0.2f,0.10f),0.13f);
        gun.Z(Ink,0,-0.22f,0.68f,0.24f,0.30f);
        for(int j=0;j<3;j++)
        {
            float x=0.146f*Mathf.Sin(j*2.0944f),y=-0.22f+0.146f*Mathf.Cos(j*2.0944f);
            gun.Z(Edge,x,y,0.86f,0.54f,0.081f);
            gun.Z(Steel,x,y,1.4f,0.14f,0.094f);
            gun.Z(Black,x,y,1.54f,0.008f,0.06f);
        }
        gun.Z(Ink,0,-0.22f,1.22f,0.12f,0.261f);
        gun.Z(Gold,0,-0.22f,1.34f,0.04f,0.259f);
    }

    public static void Tread(MeshPart baseUnit,int side)
    {
        float x=side*0.695f;
        baseUnit.Box(Black,P(x,0.375f,0),0.7f,0.69f,1.88f,0.134f);
        for(int j=-1;j<=1;j++)
        {
            var p=P(x+side*0.352f,0.36f,j*0.556f);
            baseUnit.Tube(Edge,p,p+P(0.04f*side,0,0),0.238f);
            baseUnit.Tube(Ink,p+P(0.04f*side,0,0),p+P(0.09f*side,0,0),0.164f);
        }
        baseUnit.Box(Blue,P(x,0.851f,0),0.86f,0.32f,2.12f,0.107f);
        baseUnit.Box(Ivory,P(x,1f,0),0.75f,0.12f,1.84f,0.045f);
    }

    public static void Shield(MeshPart wing,int side)
    {
        wing.Box(Steel,P(0,0.32f,-0.54f),0.47f,0.44f,1.09f,0.11f);
        wing.Box(Ink,P(0,0,0),1.32f,1.63f,0.38f,0.19f);
        wing.Box(Blue,P(0,0.04f,0.16f),1.245f,1.44f,0.30f,0.18f);
        wing.Box(Ivory,P(side*0.42f,0.05f,0.31f),0.23f,1.29f,0.155f,0.073f);
        wing.Box(Sky,P(-side*0.17f,0.49f,0.31f),0.81f,0.31f,0.105f,0.063f);
        wing.Box(Ink,P(-side*0.166f,0.49f,0.37f),0.69f,0.133f,0.057f,0.025f);
        wing.Box(Led,P(-side*0.166f,0.495f,0.402f),0.505f,0.063f,0.026f);
        wing.Box(White,P(-side*0.15f,0.052f,0.335f),0.58f,0.115f,0.054f,0.016f,R(0,0,-side*34));
        wing.Box(White,P(-side*0.15f,-0.145f,0.335f),0.58f,0.115f,0.054f,0.016f,R(0,0,-side*34));
        wing.Box(Steel,P(0,-0.615f,0.23f),1.23f,0.34f,0.36f,0.061f);
        for(int k=-2;k<=2;k++)wing.Box(Gold,P(k*0.211f,-0.616f,0.416f),0.115f,0.212f,0.03f,0,R(0,0,-side*32));
        foreach(int k in Sides)wing.Z(Steel,side*0.42f,k*0.405f,0.384f,0.034f,0.058f);
    }

    public static void Flamer(MeshPart nozzle,MeshPart body,int side)
    {
        float x=side*0.61f;
        body.Y(Ink,x,-0.49f,-0.68f,1.66f,0.39f);
        body.Y(Heat,x,-0.35f,-0.68f,1.38f,0.412f);
        body.Y(Gold,x,1.025f,-0.68f,0.166f,0.41f,0.23f);
        body.Y(Steel,x,1.19f,-0.68f,0.183f,0.18f);
        body.Y(Black,x,1.374f,-0.68f,0.018f,0.123f);
        foreach(int k in Sides) body.Y(Ink,x,0.26f+k*0.466f,-0.68f,0.129f,0.433f);
        body.Y(Ivory,x,0.45f,-0.68f,0.1f,0.419f);
        body.Tube(Black,P(x,0.3f,-0.73f),P(1.31f*side,0.1f,-0.67f),0.092f);
        body.Tube(Black,P(1.31f*side,0.1f,-0.67f),P(1.12f*side,-0.17f,-0.12f),0.092f);
        nozzle.Box(Blue,P(0,0,0),0.62f,0.65f,0.83f,0.15f);
        nozzle.Box(Ivory,P(0,0.257f,-0.013f),0.635f,0.241f,0.85f,0.111f);
        nozzle.Z(Ink,0,-0.055f,0.28f,0.61f,0.32f);
        nozzle.Z(Heat,0,-0.055f,0.61f,0.207f,0.339f);
        nozzle.Z(Steel,0,-0.055f,0.86f,0.377f,0.28f,0.41f);
        nozzle.Z(Ink,0,-0.055f,1.23f,0.175f,0.422f);
        nozzle.Z(Gold,0,-0.055f,1.404f,0.024f,0.325f);
        nozzle.Z(Black,0,-0.055f,1.43f,0.025f,0.249f);
        nozzle.Z(Heat,0,-0.055f,1.456f,0.014f,0.143f);
        nozzle.Z(Gold,0,-0.055f,1.473f,0.012f,0.083f);
        for(int i=-1;i<=1;i++)nozzle.Box(Gold,P(i*0.136f,0.381f,0.03f),0.068f,0.017f,0.37f);
    }
}
