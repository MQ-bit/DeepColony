using UnityEditor;
using UnityEngine;

// 메카와 UnitDemo 씬이 함께 쓰는 색과 재질
public static class MechPalette
{
    public const string Folder = "Assets/03_Model/ColonyMechs/";
    public const int Ink=0, Steel=1, Blue=2, Sky=3, Ivory=4, White=5, Glass=6, Led=7, Gold=8, Heat=9, Black=10, Edge=11, Rust=12, Dust=13, Ground=14, Light=15;
    public static readonly string[] Colors = {
        "202938","455265","35578A","6187B6","D8D8CB","F5F0D7","0E1C2B","69EBFF",
        "FFB842","DB4E27","111720","8896A4","723E33","B86440","333A44","BFF9FF"
    };
    public static Material paint;

    public static readonly int[] Sides={-1,1};
    public static Vector3 P(float x,float y,float z) => new Vector3(x,y,z);
    public static Quaternion R(float x=0,float y=0,float z=0) => Quaternion.Euler(x,y,z);
    public static MeshPart New(Transform parent,string name,Vector3 p)=>new MeshPart(parent,name,p,Folder,Colors.Length,paint);

    public static void Build()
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
}
