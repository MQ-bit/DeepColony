using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// 면을 쌓아 메시 하나를 빚는 도구. 메카는 각진 Box, 몬스터의 몸은 둥근 Soft와 Taper를 쓴다.
public sealed class MeshPart
{
    public readonly Transform t;
    readonly string folder;
    readonly int shades;
    readonly Material skin;
    readonly List<Vector3> v=new List<Vector3>();
    readonly List<Vector2> uv=new List<Vector2>();
    readonly List<int> indices=new List<int>();
    public MeshPart(Transform parent,string name,Vector3 p,string folder,int shades,Material skin)
    {
        t=new GameObject(name).transform;
        t.SetParent(parent,false);
        t.localPosition=p;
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
            Vector3 Pt(float u,float l)=>p+q*new Vector3(u,l,at);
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
            var dir=q*new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),0);
            back[i]=a+r*dir;front[i]=b+end*dir;
        }
        Join(back,front,c);
        System.Array.Reverse(back);Face(c,back);Face(c,front);
    }
    public void Z(int c,float x,float y,float z,float length,float radius,float end=-1,int count=10)
        =>Tube(c,new Vector3(x,y,z),new Vector3(x,y,z+length),radius,end,count);
    public void Y(int c,float x,float y,float z,float length,float radius,float end=-1,int count=10)
        =>Tube(c,new Vector3(x,y,z),new Vector3(x,y+length,z),radius,end,count);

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
                ring[j]=p+q*new Vector3(w/2*r*Pow(Mathf.Sin(lon)),-h/2*Pow(Mathf.Cos(lat)),depth/2*r*Pow(Mathf.Cos(lon)));
            }
            rings.Add(ring);
        }
        Loft(c,p-q*new Vector3(0,h/2,0),rings,p+q*new Vector3(0,h/2,0));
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
