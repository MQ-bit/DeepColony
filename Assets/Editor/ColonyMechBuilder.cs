using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using DeepColony.Game;

// 로컬 +Z가 정면. 가동부마다 메시 하나와 공통 팔레트를 쓴다.
public static class ColonyMechBuilder
{
    const string Folder = "Assets/03_Model/ColonyMechs/";
    const string ScenePath = "Assets/00_Scene/UnitDemo.unity";
    const int Ink=0, Steel=1, Blue=2, Sky=3, Ivory=4, White=5, Glass=6, Led=7, Gold=8, Heat=9, Black=10, Edge=11, Rust=12, Dust=13, Ground=14, Light=15;
    static readonly string[] Colors = {
        "202938","455265","35578A","6187B6","D8D8CB","F5F0D7","0E1C2B","69EBFF",
        "FFB842","DB4E27","111720","8896A4","723E33","B86440","333A44","BFF9FF"
    };
    static Material paint;
    static Vector3 P(float x,float y,float z) => new Vector3(x,y,z);
    static Quaternion R(float x=0,float y=0,float z=0) => Quaternion.Euler(x,y,z);
    static Transform Node(Transform parent,string name,Vector3 p)
    {
        var t=new GameObject(name).transform;
        t.SetParent(parent,false);
        t.localPosition=p;
        return t;
    }

    // MonsterBuilder도 이 도구로 빚는다. 메카는 각진 Box, 몬스터의 몸은 둥근 Soft와 Taper를 쓴다.
    internal sealed class Part
    {
        public readonly Transform t;
        readonly string folder;
        readonly int shades;
        readonly Material skin;
        readonly List<Vector3> v=new List<Vector3>();
        readonly List<Vector2> uv=new List<Vector2>();
        readonly List<int> indices=new List<int>();
        public Part(Transform parent,string name,Vector3 p):this(parent,name,p,Folder,Colors.Length,paint) { }
        public Part(Transform parent,string name,Vector3 p,string folder,int shades,Material skin)
        {
            t=Node(parent,name,p);
            this.folder=folder;this.shades=shades;this.skin=skin;
        }

        void Face(int color,params Vector3[] points)
        {
            int start=v.Count;
            foreach(var point in points)
            {
                v.Add(point);
                uv.Add(new Vector2((color+0.5f)/shades,0.5f));
            }
            for(int j=2;j<points.Length;j++)
            {
                indices.Add(start);indices.Add(start+j-1);indices.Add(start+j);
            }
        }

        void Join(Vector3[] back,Vector3[] front,int c)
        {
            for(int i=0;i<back.Length;i++)
            {
                int j=(i+1)%back.Length;
                Face(c,back[i],back[j],front[j],front[i]);
            }
        }

        public void Box(int c,Vector3 p,float w,float h,float depth,float cut=0,Quaternion? rotation=null)
        {
            var q=rotation??Quaternion.identity;
            float x=w/2,y=h/2,z=depth/2;
            cut=Mathf.Min(cut,Mathf.Min(x,y)*0.84f);
            float bevel=Mathf.Min(cut*0.48f,z*0.45f);
            Vector3[] Ring(float at,float b)
            {
                float a=x-b,d=y-b,k=cut-b*0.55f;
                Vector3 Pt(float u,float l)=>p+q*P(u,l,at);
                if(cut==0) return new[]{Pt(a,-d),Pt(a,d),Pt(-a,d),Pt(-a,-d)};
                return new[]{Pt(a,-d+k),Pt(a,d-k),Pt(a-k,d),Pt(-a+k,d),Pt(-a,d-k),Pt(-a,-d+k),Pt(-a+k,-d),Pt(a-k,-d)};
            }
            var back=Ring(-z+bevel,0);
            var front=Ring(z-bevel,0);
            Join(back,front,c);
            if(bevel>0)
            {
                var a=Ring(-z,bevel);var b=Ring(z,bevel);
                Join(a,back,c);Join(front,b,c);
                back=a;front=b;
            }
            System.Array.Reverse(back);Face(c,back);Face(c,front);
        }

        // 창, 포신, 관절, 유압 호스를 같은 단면 도구로 조립한다.
        public void Tube(int c,Vector3 a,Vector3 b,float r,float end=-1,int count=10)
        {
            if(end<0)end=r;
            var q=Quaternion.FromToRotation(Vector3.forward,(b-a).normalized);
            var back=new Vector3[count];var front=new Vector3[count];
            for(int i=0;i<count;i++)
            {
                float angle=(i+0.5f)*Mathf.PI*2/count;
                var dir=q*P(Mathf.Cos(angle),Mathf.Sin(angle),0);
                back[i]=a+r*dir;front[i]=b+end*dir;
            }
            Join(back,front,c);
            System.Array.Reverse(back);Face(c,back);Face(c,front);
        }
        public void Z(int c,float x,float y,float z,float length,float radius,float end=-1,int count=10)
            =>Tube(c,P(x,y,z),P(x,y,z+length),radius,end,count);
        public void Y(int c,float x,float y,float z,float length,float radius,float end=-1,int count=10)
            =>Tube(c,P(x,y,z),P(x,y+length,z),radius,end,count);

        // 정점을 이웃 면과 나눠 써서 RecalculateNormals가 매끈하게 잇는다. 고리는 축 방향으로 쌓는다.
        void Loft(int color,Vector3 first,List<Vector3[]> rings,Vector3 last)
        {
            int start=v.Count,n=rings[0].Length,top=start+n*(rings.Count-1),tail=start+n*rings.Count;
            foreach(var ring in rings)v.AddRange(ring);
            v.Add(first);v.Add(last);
            while(uv.Count<v.Count)uv.Add(new Vector2((color+0.5f)/shades,0.5f));
            for(int i=0;i<n;i++)
            {
                int j=(i+1)%n;
                indices.AddRange(new[]{tail,start+j,start+i,tail+1,top+i,top+j});
                for(int k=start;k<top;k+=n)indices.AddRange(new[]{k+i,k+j,k+n+j,k+i,k+n+j,k+n+i});
            }
        }

        /// <summary>모서리가 둥근 상자. 크기는 Box와 같이 바깥 치수다.</summary>
        public void Soft(int c,Vector3 p,float w,float h,float depth,Quaternion? rotation=null)
        {
            float size=Mathf.Max(w,h,depth);
            int cols=size<0.3f?8:size<0.7f?12:16,rows=cols/2;
            var q=rotation??Quaternion.identity;
            float Pow(float x)=>Mathf.Sign(x)*Mathf.Pow(Mathf.Abs(x),0.7f);
            var rings=new List<Vector3[]>();
            for(int i=1;i<rows;i++)
            {
                float lat=Mathf.PI*i/rows;
                var ring=new Vector3[cols];
                for(int j=0;j<cols;j++)
                {
                    float lon=2*Mathf.PI*j/cols,r=Pow(Mathf.Sin(lat));
                    ring[j]=p+q*P(w/2*r*Pow(Mathf.Sin(lon)),-h/2*Pow(Mathf.Cos(lat)),depth/2*r*Pow(Mathf.Cos(lon)));
                }
                rings.Add(ring);
            }
            Loft(c,p-q*P(0,h/2,0),rings,p+q*P(0,h/2,0));
        }

        /// <summary>a에서 b로 휘어 가는 매끈한 팔다리와 뿔. bend는 가운데를 밀어내는 양이다.</summary>
        public void Taper(int c,Vector3 a,Vector3 b,float r,float end=0,Vector3 bend=default)
        {
            int cols=r<0.1f?8:12,rows=cols/2;
            var mid=(a+b)/2+bend*2;
            var side=Vector3.Cross(b-a,Mathf.Abs((b-a).normalized.y)>0.9f?Vector3.forward:Vector3.up);
            var rings=new List<Vector3[]>();
            for(int i=0;i<rows;i++)
            {
                float u=i/(end>0?rows-1f:rows);
                var at=Vector3.Lerp(Vector3.Lerp(a,mid,u),Vector3.Lerp(mid,b,u),u);
                var dir=Vector3.Lerp(mid-a,b-mid,u).normalized;
                var x=Vector3.ProjectOnPlane(side,dir).normalized;
                var y=Vector3.Cross(dir,x);
                var ring=new Vector3[cols];
                for(int j=0;j<cols;j++)
                {
                    float w=2*Mathf.PI*j/cols;
                    ring[j]=at+Mathf.Lerp(r,end,u)*(Mathf.Cos(w)*x+Mathf.Sin(w)*y);
                }
                rings.Add(ring);
            }
            Loft(c,a,rings,b);
        }

        public void Save(string name)
        {
            var path=folder+name+".asset";
            var m=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool create=!m;
            if(create)m=new Mesh{name=name};else m.Clear();
            m.SetVertices(v);m.SetUVs(0,uv);m.SetTriangles(indices,0);
            m.RecalculateNormals();m.RecalculateBounds();
            if(create)AssetDatabase.CreateAsset(m,path);else EditorUtility.SetDirty(m);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=m;
            t.gameObject.AddComponent<MeshRenderer>().sharedMaterial=skin;
        }
    }

    static readonly int[] Sides={-1,1};

    static void Cabin(Part body,Part head,int kind)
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
            head.Z(Light,s*0.24f-0.02f,0.025f,0.61f,0.013f,0.033f);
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

    static void Leg(Part leg,int side,bool spider)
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

    static void Rifle(Part gun,int s)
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

    static void Tread(Part baseUnit,int side)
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

    static void Shield(Part wing,int side)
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

    static void Flamer(Part nozzle,Part body,int side)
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

    static readonly string[] Names={"Kestrel","Bastion","Cinder"};
    static void MakeUnit(int kind)
    {
        string name=Names[kind];
        var root=new GameObject(name);
        try
        {
            var rig=root.AddComponent<MechRig>();
            rig.role=(MechRig.Role)kind;
            float y=kind==1?1.38f:1.115f;
            var chassis=new Part(root.transform,"Chassis",Vector3.zero);
            chassis.Y(Ink,0,0.71f,0,0.26f,0.45f);
            chassis.Box(Blue,P(0,0.81f,0),kind==1?1.62f:0.96f,0.29f,0.78f,0.105f);
            var body=new Part(root.transform,"Turret",P(0,y,0));
            var head=new Part(body.t,"Cabin",P(0,kind==1?0.79f:0.689f,0.035f));
            rig.turret=body.t;rig.cabin=head.t;
            Cabin(body,head,kind);
            var legs=new List<Transform>();
            foreach(int s in Sides)
            {
                if(kind==1)
                {
                    Tread(chassis,s);
                    body.Box(Blue,P(s*0.81f,0.29f,0),0.78f,0.8f,1.1f,0.205f);
                    body.Box(Ivory,P(s*0.83f,0.63f,0),0.68f,0.25f,1.03f,0.091f);
                    for(int j=0;j<3;j++)body.Box(Steel,P(s*0.83f,0.765f,-0.31f+j*0.19f),0.47f,0.044f,0.09f);
                }
                else
                {
                    int count=kind==0?1:2;
                    for(int j=0;j<count;j++)
                    {
                        var leg=new Part(root.transform,"Strut"+legs.Count,P(s*(kind==0?0.36f:0.784f),0,kind==0?0:(j==0?0.55f:-0.61f)));
                        if(kind==2)leg.t.localRotation=R(0,s*(j==0?23:154));
                        Leg(leg,s,kind==2);
                        legs.Add(leg.t);
                        leg.Save(name+"Leg"+s+(j==0?"":"Rear"));
                    }
                }
                var arm=new Part(body.t,s<0?"Port":"Starboard",kind==1?P(s*0.716f,-0.318f,1.135f):P(s*(kind==2?0.915f:0.811f),0.088f,0.046f));
                if(s<0)rig.port=arm.t;else rig.starboard=arm.t;
                if(kind==0)Rifle(arm,s);
                else if(kind==1){Shield(arm,s);arm.t.localRotation=R(0,s*14);}
                else Flamer(arm,body,s);
                arm.Save(name+arm.t.name);
                if(kind!=1)
                {
                    if(rig.effects==null)rig.effects=new Transform[2];
                    var fx=new Part(arm.t,"Discharge",kind==0?P(0,-0.22f,1.545f):P(0,-0.055f,1.48f));
                    float length=kind==0?0.55f:1.66f;
                    fx.Z(Gold,0,0,0,length,0.175f,0.012f,7);
                    for(int j=0;j<5;j++)
                    {
                        float a=j*1.25664f;
                        var dir=P(Mathf.Sin(a),Mathf.Cos(a),0);
                        fx.Tube(kind==0?White:Heat,dir*0.13f,dir*0.32f+Vector3.forward*(length*(0.36f+j*0.103f)),0.102f,0.01f,6);
                    }
                    fx.Save(name+"Discharge");
                    rig.effects[s<0?0:1]=fx.t;
                    fx.t.gameObject.SetActive(false);
                }
            }
            if(kind==1)
            {
                var link=new Part(chassis.t,"TrackPlate",Vector3.zero);
                foreach(int side in Sides)
                    link.Box(Steel,P(side*0.695f,0,0),0.74f,0.13f,0.16f,0.023f);
                link.Save("BastionTrackPlate");
                rig.links=new Transform[24];
                rig.links[0]=link.t;
                for(int i=1;i<rig.links.Length;i++)
                {
                    rig.links[i]=Object.Instantiate(link.t,chassis.t);
                    rig.links[i].name="TrackPlate"+i;
                }
                MechRig.Roll(rig.links,0);
            }
            rig.legs=legs.ToArray();
            body.Save(name+"Turret");head.Save(name+"Cabin");chassis.Save(name+"Chassis");
            root.transform.localScale=Vector3.one*(kind==0?0.96f:kind==1?1.08f:0.965f);
            PrefabUtility.SaveAsPrefabAsset(root,MonsterBuilder.PrefabFolder+name+".prefab");
        }
        finally{Object.DestroyImmediate(root);}
    }

    static void Palette()
    {
        var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"Enamel.asset");
        bool create=!texture;
        if(create)texture=new Texture2D(Colors.Length,1,TextureFormat.RGBA32,false);
        texture.filterMode=FilterMode.Point;
        texture.wrapMode=TextureWrapMode.Clamp;
        texture.name="Enamel";
        for(int i=0;i<Colors.Length;i++)
        {
            ColorUtility.TryParseHtmlString("#"+Colors[i],out var color);
            texture.SetPixel(i,0,color);
        }
        texture.Apply();
        if(create)AssetDatabase.CreateAsset(texture,Folder+"Enamel.asset");
        else EditorUtility.SetDirty(texture);
        paint=AssetDatabase.LoadAssetAtPath<Material>(Folder+"Enamel.mat");
        if(!paint)
        {
            paint=new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(paint,Folder+"Enamel.mat");
        }
        paint.SetTexture("_BaseMap",texture);
        paint.SetColor("_BaseColor",Color.white);
        paint.SetFloat("_Smoothness",0.32f);
        paint.SetFloat("_Metallic",0.11f);
        EditorUtility.SetDirty(paint);
    }

    static void Sign(Transform parent,string title,Vector3 pos,float fontSize,Color color)
    {
        var label=Node(parent,title,pos);
        var tm=label.gameObject.AddComponent<TextMesh>();
        tm.text=title;
        tm.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        tm.fontSize=80;
        tm.characterSize=fontSize/8f;
        tm.anchor=TextAnchor.MiddleCenter;
        tm.alignment=TextAlignment.Center;
        tm.fontStyle=FontStyle.Bold;
        tm.color=color;
        label.localRotation=R(32);
        var renderer=label.GetComponent<MeshRenderer>();
        renderer.sharedMaterial=tm.font.material;
        renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows=false;
    }

    static readonly string[] Units={"Worker","Kestrel","Bastion","Cinder","Nibbler","Spitter","Stomper","Flapper"};
    // 아군은 갑판 위 한 줄, 몬스터는 갑판 앞 땅 위 한 줄
    static Vector3 Pad(int i)=>i<4?P((i-1.5f)*4.86f,0,0):P((i-5.5f)*4.86f,-0.15f,-12f);

    static void Deck(Transform parent)
    {
        var stage=new Part(parent,"Service deck",Vector3.zero);
        stage.Box(Ground,P(0,-0.48f,0),80,0.31f,80);
        for(int i=-10;i<=10;i++)
        for(int j=-9;j<=9;j++)
        {
            stage.Box((i+j)%4==0?Rust:Dust,P(i*2.48f,-0.316f,j*2.48f),2.45f,0.105f,2.45f,0.027f);
        }
        stage.Box(Ink,P(0,-0.18f,-0.3f),25,0.29f,8.8f);
        for(int i=-5;i<=5;i++)stage.Box(Steel,P(i*2.1f,-0.046f,-0.3f),2.078f,0.043f,8.69f);
        foreach(int side in Sides)
        {
            float z=side>0?4f:-4.6f;
            stage.Box(Black,P(0,-0.03f,z),29,0.18f,0.59f);
            stage.Box(Gold,P(0,0.071f,z-0.215f*side),29,0.025f,0.05f);
            for(int i=-17;i<=17;i++)stage.Box(Steel,P(i*0.7f,0.079f,z+0.05f*side),0.54f,0.04f,0.295f);
        }
        for(int i=-5;i<=5;i++)
        {
            float x=i*2.48f;
            stage.Box(Ink,P(x,0.046f,6.45f),2.38f,0.61f,0.68f,0.09f);
            stage.Box(Edge,P(x,0.36f,6.45f),2.38f,0.12f,0.72f,0.041f);
            stage.Box(Gold,P(x,0.159f,6.099f),0.66f,0.139f,0.069f);
        }
        for(int i=0;i<Units.Length;i++)
        {
            var o=Pad(i);
            stage.Y(Black,o.x,o.y-0.026f,o.z,0.18f,2.204f,2.19f,12);
            stage.Y(i>2?Heat:Sky,o.x,o.y+0.155f,o.z,0.056f,2.133f,2.112f,12);
            stage.Y(Ink,o.x,o.y+0.211f,o.z,0.108f,2.065f,2.005f,12);
            stage.Y(Steel,o.x,o.y+0.319f,o.z,0.066f,1.84f,1.81f,12);
            for(int j=0;j<12;j++)
            {
                var rot=R(0,j*30);
                stage.Box(j%3==0?Gold:Edge,o+P(0,0.327f,0)+rot*P(0,0,1.878f),j%3==0?0.43f:0.079f,0.018f,0.095f,0,rot);
            }
            stage.Box(Ink,o+P(0,0.207f,-2.96f),4.17f,0.66f,0.249f,0.091f,R(32));
            var at=o+P(0,0.207f,-2.96f)+R(32)*P(0,0,-0.14f);
            var accent=i>2?new Color(1,0.54f,0.24f):new Color(0.48f,0.85f,1);
            Sign(parent,"0"+(i+1),at+Vector3.left*1.56f,0.302f,accent);
            Sign(parent,Units[i].ToUpperInvariant(),at+Vector3.right*0.27f,0.366f,Color.white);
        }
        stage.Save("ServiceDeck");
    }

    static void MakeScene()
    {
        var previous=SceneManager.GetActiveScene();
        var demo=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
        try
        {
            SceneManager.SetActiveScene(demo);
            var root=new GameObject("UnitDemo");
            var show=root.AddComponent<UnitDemo>();
            var light=Node(root.transform,"Key",Vector3.zero).gameObject.AddComponent<Light>();
            light.type=LightType.Directional;
            light.intensity=1.56f;light.color=new Color(1,0.926f,0.855f);
            light.transform.rotation=R(48,-32);
            light.shadows=LightShadows.Soft;
            RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight=new Color(0.74f,0.79f,0.9f);
            RenderSettings.fog=false;
            var cam=Node(root.transform,"Main Camera",Vector3.zero).gameObject.AddComponent<Camera>();
            cam.tag="MainCamera";cam.orthographic=true;cam.orthographicSize=6.4f;
            cam.backgroundColor=new Color(0.13f,0.17f,0.24f);
            cam.clearFlags=CameraClearFlags.SolidColor;
            cam.transform.rotation=R(24);
            cam.transform.position=P(0,0.97f,-5.4f)-cam.transform.forward*20f;
            show.showcaseCamera=cam;
            Deck(root.transform);
            show.units=new Transform[Units.Length];
            for(int i=0;i<Units.Length;i++)
            {
                var prefab=i==0?Resources.Load<GameObject>("ColonyWorker"):AssetDatabase.LoadAssetAtPath<GameObject>(MonsterBuilder.PrefabFolder+Units[i]+".prefab");
                var t=((GameObject)PrefabUtility.InstantiatePrefab(prefab,root.transform)).transform;
                t.localPosition=Pad(i)+Vector3.up*0.385f;
                t.localRotation=R(0,i==2?167:155);
                PrefabUtility.RecordPrefabInstancePropertyModifications(t);
                show.units[i]=t;
            }
            if(!EditorSceneManager.SaveScene(demo,ScenePath))throw new System.Exception("UnitDemo save failed");
        }
        finally
        {
            SceneManager.SetActiveScene(previous);
            EditorSceneManager.CloseScene(demo,true);
        }
    }

    [MenuItem("Tools/DeepColony/Rebuild Mech Assets")]
    public static void Generate()
    {
        if(SceneManager.GetSceneByPath(ScenePath).isLoaded || EditorApplication.isPlaying)
            throw new System.InvalidOperationException("Close UnitDemo and exit Play Mode before rebuilding.");
        if(!AssetDatabase.IsValidFolder(Folder.TrimEnd('/')))AssetDatabase.CreateFolder("Assets/03_Model","ColonyMechs");
        Palette();
        for(int i=0;i<3;i++)MakeUnit(i);
        MakeScene();
        AssetDatabase.SaveAssetIfDirty(paint);
        foreach(string guid in AssetDatabase.FindAssets("",new[]{Folder.TrimEnd('/')}))
            AssetDatabase.SaveAssetIfDirty(AssetDatabase.LoadMainAssetAtPath(AssetDatabase.GUIDToAssetPath(guid)));
    }
}
