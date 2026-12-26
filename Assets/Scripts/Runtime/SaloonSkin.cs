using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

// The Horizon exterior of the starter Saloon (Codex, Tools/SaloonV2; approved by Ishaan 2026-12-26): a look attached to the existing
// vehicle, never a second car controller. Physics, colliders, wheels, seats, doors and identity stay the Saloon's.
public sealed partial class SaloonSkin : MonoBehaviour
{
    readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();
    readonly List<Rubber> tyres = new List<Rubber>();
    readonly List<Surface> painted = new List<Surface>();
    readonly Dictionary<string,MeshFilter> targets=new Dictionary<string,MeshFilter>();
    T Own<T>(T asset) where T:UnityEngine.Object {owned.Add(asset);return asset;}
    static string FileAt(string file) => Path.Combine(Application.dataPath,"..",file);
    Texture2D Read(string name,bool readable=false) {
        var t=Own(new Texture2D(2,2,TextureFormat.RGBA32,true));
        if(!t.LoadImage(File.ReadAllBytes(FileAt(name)),!readable))throw new IOException(name);
        t.anisoLevel=4;return t;
    }
    /// <summary>The Horizon exterior's files beside the player (v2.mesh, soil.png, trim.png, emit.png), made by Tools/SaloonV2 (Codex,
    /// approved by Ishaan 2026-12-26). Without them the starter car keeps its built model. Permanent integration as Unity assets, with
    /// matching distant meshes, is still to come (MASTER_ROADMAP PT-1a).</summary>
    public static bool Available => File.Exists(FileAt("v2.mesh"));
    public static void Mount(KesarPlayer player) {
        if(!Available)return;
        var starter=KesarVehicle.ClaimStarter();
        foreach(var car in DrivableCar.All) {
            if(!car || (starter ? car.gameObject!=starter.gameObject : !KesarVehicle.IsBuiltStarter(car)) || car.GetComponent<SaloonSkin>())continue;
            car.gameObject.AddComponent<SaloonSkin>().player=player;
            return;
        }
        Debug.LogError("[SaloonV2] Missing starter car");
    }
    KesarPlayer player;
    Material paint,glass,trim;
    DrivableCar car;
    class Surface {
        public MeshFilter filter;public Vector2[] uv;public int[] triangles;
    }
    class Rubber {
        public Mesh mesh; public Vector2[] uv; public List<int> tread=new List<int>();
        public WheelCollider wheel; public float wear;public int stage=-1;
        public void Set(float value) {
            wear=Mathf.Clamp01(value);
            int newStage=Mathf.Min(7,(int)(wear*8));
            if(newStage==stage)return;
            foreach(int j in tread)uv[j].x+=(newStage-stage)*.125f;
            mesh.uv=uv; stage=newStage;
        }
    }
    bool horizon;
    void Start() {
        car=GetComponent<DrivableCar>();
        var look=GetComponent<CarLook>();
        if(!look || !look.mirrored)throw new InvalidOperationException("Expected right-hand-drive Saloon");
        foreach(var f in look.model.GetComponentsInChildren<MeshFilter>(true))
            if(!f.name.StartsWith("LOD"))targets[f.name]=f;
        Material Source(string name)=>targets[name].GetComponent<Renderer>().sharedMaterial;
        paint=Own(new Material(Source("Body")));
        trim=Own(new Material(Source("Interior")));
        glass=Own(new Material(Source("Glass_Front")));
        trim.SetTexture("_BaseMap",Read("trim.png"));
        horizon=File.Exists(FileAt("emit.png"));
        if(horizon){
            paint.SetColor("_BaseColor",new Color(.49f,.652f,.705f));
            paint.SetFloat("_Metallic",.4f);
            trim.SetTexture("_EmissionMap",Read("emit.png"));
            trim.SetColor("_EmissionColor",Color.white*2.2f);
            trim.EnableKeyword("_EMISSION");
        }
        InitFinish();
        using(var r=new BinaryReader(File.OpenRead(FileAt("v2.mesh")))) {
            int count=r.ReadInt32();
            for(int j=0;j<count;j++)Install(r);
            if(r.BaseStream.Position!=r.BaseStream.Length)throw new InvalidDataException("Trailing mesh bytes");
        }
        if(tyres.Count!=4 || painted.Count!=5)throw new InvalidDataException("Unexpected panel or wheel count");
        Debug.Log($"[SaloonV2] ready {painted.Count} paint groups, {tyres.Count} wheels. F8 rain, F9 condition.");
        ready=true;
        var args=Environment.GetCommandLineArgs();int photo=Array.IndexOf(args,"-saloonPhotos");
        if(photo>=0 && photo+1<args.Length)StartCoroutine(Review(args[photo+1]));
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-saloonCheck")>=0)SelfTest();
    }
    void Install(BinaryReader r) {
        string name=r.ReadString();
        Vector3 Vec()=>new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
        var origin=Vec();
        int n=r.ReadInt32(),groups=r.ReadInt32();
        if(n<1||n>500000||groups<1||groups>3)throw new InvalidDataException(name);
        var filter=targets[name];
        var tr=filter.transform;
        var toLocal=tr.worldToLocalMatrix*transform.localToWorldMatrix;
        var normals=toLocal.inverse.transpose;
        Vector3 Rhd(Vector3 v)=>new Vector3(v.x,v.z,-v.y);
        bool spinning=name.StartsWith("Wheel_")||name=="SteerWheel"||name.StartsWith("Needle_");
        var verts=new Vector3[n];var normal=new Vector3[n];var uv=new Vector2[n];
        var pivot=spinning?Vector3.zero:toLocal.MultiplyPoint3x4(Rhd(origin));
        for(int k=0;k<n;k++){
            verts[k]=toLocal.MultiplyVector(Rhd(Vec()))+pivot;
            normal[k]=normals.MultiplyVector(Rhd(Vec())).normalized;
            uv[k]=new Vector2(r.ReadSingle(),r.ReadSingle());
        }
        var mesh=Own(new Mesh{name="Saloon V2 "+name,indexFormat=UnityEngine.Rendering.IndexFormat.UInt32});
        mesh.vertices=verts;mesh.normals=normal;mesh.uv=uv;mesh.subMeshCount=groups;
        var mats=new Material[groups];
        for(int g=0;g<groups;g++){
            int slot=r.ReadInt32(),len=r.ReadInt32();
            int[] idx=new int[len];
            bool flip=toLocal.determinant<0;
            for(int j=0;j<len;j+=3) {
                idx[j]=r.ReadInt32();idx[j+(flip?2:1)]=r.ReadInt32();idx[j+(flip?1:2)]=r.ReadInt32();
            }
            mesh.SetTriangles(idx,g);
            mats[g]=slot==0?paint:slot==1?trim:glass;
            if(slot==0)painted.Add(new Surface{filter=filter,uv=uv,triangles=idx});
        }
        mesh.RecalculateBounds();
        if(name.StartsWith("Wheel_")){
            var wheel=new Rubber{mesh=mesh,uv=uv};
            float nearest=float.MaxValue;
            foreach(var c in new[]{car.frontLeft,car.frontRight,car.rearLeft,car.rearRight}){
                float sq=(c.transform.position-tr.position).sqrMagnitude;
                if(sq<nearest){nearest=sq;wheel.wheel=c;}
            }
            for(int j=0;j<n;j++){
                if((int)(uv[j].x*8)!=2 || (int)(uv[j].y*8)!=6)continue;
                uv[j].x-=3*.125f;uv[j].y-=6*.125f;wheel.tread.Add(j);
            }
            if(wheel.tread.Count==0)throw new InvalidDataException("Missing tread "+name);
            wheel.Set(0);tyres.Add(wheel);
        }
        filter.sharedMesh=mesh;
        if(!name.StartsWith("Glow_"))filter.GetComponent<Renderer>().sharedMaterials=mats;
    }
    void OnDestroy(){foreach(var item in owned)if(item)Destroy(item);}
}
