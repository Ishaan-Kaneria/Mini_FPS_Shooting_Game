using UnityEngine;
using UnityEngine.InputSystem;
using System.IO;

public sealed partial class LocalPlay
{
    Transform yard,gun,flash;
    Camera view;
    AudioSource shots;
    Mesh[,] run=new Mesh[2,12];
    readonly MeshFilter[] bodies=new MeshFilter[Horde.Limit];
    readonly Transform[] drops=new Transform[112],pools=new Transform[32];
    readonly Vector3[] velocity=new Vector3[112];
    readonly float[] life=new float[112];
    int drop,pool;
    float yaw,pitch,kick,hitFlash;
    const int YardLayer=30;
    static Vector3 Ground(Vector2 p,float y=0)=>new Vector3(p.x,y,p.y);
    void LoadSoldiers(){
        string path=Path.Combine(Application.dataPath,"..","unit.bin");
        using(var file=new BinaryReader(File.OpenRead(path))){
            for(int lod=0;lod<2;lod++){
                int n=file.ReadInt32(),count=file.ReadInt32();
                var uv=new Vector2[n];var indices=new int[count];
                for(int i=0;i<n;i++){int key=file.ReadUInt16();uv[i]=new Vector2(((key%256)+.5f)/256,((key/256)+.5f)/128);}
                for(int i=0;i<count;i++)indices[i]=file.ReadUInt16();
                for(int frame=0;frame<12;frame++){
                    var vertices=new Vector3[n];
                    for(int i=0;i<n;i++)vertices[i]=new Vector3(file.ReadSingle(),file.ReadSingle(),file.ReadSingle());
                    var mesh=new Mesh{name="Grunt | infected "+frame,vertices=vertices,uv=uv,triangles=indices};
                    mesh.RecalculateNormals();mesh.RecalculateBounds();
                    run[lod,frame]=mesh;
                }
            }
        }
        var map=new Texture2D(256,128,TextureFormat.RGBA32,false){filterMode=FilterMode.Point};
        var colors=new Color32[32768];
        for(int i=0;i<colors.Length;i++)colors[i]=new Color32((byte)(4+(i>>10)*8),(byte)(4+((i>>5)&31)*8),(byte)(4+(i&31)*8),255);
        map.SetPixels32(colors);map.Apply(false,true);
        var shader=Shader.Find("Universal Render Pipeline/Lit")??Shader.Find("Universal Render Pipeline/Simple Lit");
        var cloth=new Material[3];
        for(int i=0;i<3;i++){
            cloth[i]=new Material(shader);
            cloth[i].SetTexture("_BaseMap",map);
            cloth[i].SetColor("_BaseColor",RGB(new uint[]{0xcafbd3,0xffbaa0,0xbdd4ff}[i]));
            cloth[i].SetFloat("_Smoothness",.1f);
            cloth[i].SetFloat("_Cull",0);
        }
        for(int i=0;i<bodies.Length;i++){
            var g=new GameObject("Infected "+i);
            g.transform.SetParent(yard,false);
            bodies[i]=g.AddComponent<MeshFilter>();
            g.AddComponent<MeshRenderer>().sharedMaterial=cloth[i%3];
            Part(g.transform,new Vector3(0,1.68f,.153f),new Vector3(.113f,.021f,.016f),0xff582a);
            Part(g.transform,new Vector3(0,.012f,0),new Vector3(.75f,.008f,.52f),0x09090e,PrimitiveType.Cylinder);
            g.SetActive(false);
        }
        var raw=File.ReadAllBytes(path+".pcm");
        var samples=new float[raw.Length/2];
        for(int i=0;i<samples.Length;i++)samples[i]=System.BitConverter.ToInt16(raw,i*2)/32768f;
        var clip=AudioClip.Create("MiniFPS rifle",samples.Length,1,44100,false);clip.SetData(samples,0);
        shots=yard.gameObject.AddComponent<AudioSource>();shots.playOnAwake=false;shots.clip=clip;shots.volume=.22f;
    }
    Transform Block(float x,float y,float z,float w,float h,float d,uint color)
        =>Part(yard,new Vector3(x,y,z),new Vector3(w,h,d),color);
    void Lamp(Vector3 pos,Color color,float radius,float intensity){
        var g=new GameObject("Yard light");g.transform.SetParent(yard,false);g.transform.localPosition=pos;
        Light l=g.AddComponent<Light>();l.type=LightType.Point;l.cullingMask=1<<YardLayer;
        l.range=radius;l.intensity=intensity;l.color=color;l.shadows=LightShadows.None;
    }
    bool citySunOn,cityHazeOn,cityFog;
    Color citySky,cityHorizon,cityGround,cityFogColor;
    FogMode cityFogMode;
    float cityDensity;
    AtmosphericVisibility cityHaze;
    void Night(bool on){
        var sun=KesarWorld.Instance.sun;
        if(on){
            citySunOn=sun && sun.enabled;
            cityHaze=FindAnyObjectByType<AtmosphericVisibility>();
            cityHazeOn=cityHaze && cityHaze.hazeOn;
            citySky=RenderSettings.ambientSkyColor;cityHorizon=RenderSettings.ambientEquatorColor;
            cityGround=RenderSettings.ambientGroundColor;cityFog=RenderSettings.fog;
            cityFogMode=RenderSettings.fogMode;cityDensity=RenderSettings.fogDensity;cityFogColor=RenderSettings.fogColor;
        }
        if(sun)sun.enabled=!on && citySunOn;
        if(cityHaze)cityHaze.hazeOn=!on && cityHazeOn;
        RenderSettings.ambientSkyColor=on?RGB(0x485378):citySky;
        RenderSettings.ambientEquatorColor=on?RGB(0x343249):cityHorizon;
        RenderSettings.ambientGroundColor=on?RGB(0x331f29):cityGround;
        RenderSettings.fogColor=on?view.backgroundColor:cityFogColor;
        RenderSettings.fogMode=on?FogMode.ExponentialSquared:cityFogMode;
        RenderSettings.fogDensity=on?.019f:cityDensity;
        RenderSettings.fog=on||cityFog;
    }
    void BuildYard(){
        yard=new GameObject("Last Signal | SLT-000012").transform;
        yard.position=WorldStreamer.ToLocal(new Vector3(-4053,142,1499));
        var go=new GameObject("Survival camera");go.transform.SetParent(yard,false);
        view=go.AddComponent<Camera>();view.clearFlags=CameraClearFlags.SolidColor;view.backgroundColor=RGB(0x100e20);
        view.cullingMask=1<<YardLayer;view.nearClipPlane=.025f;view.farClipPlane=110;view.fieldOfView=74;
        Block(0,-.11f,0,68,.22f,48,0x242735);
        for(int i=-5;i<=5;i++)Block(6*i,.002f,0,.04f,.003f,46,0x10121b);
        for(int i=-3;i<=3;i++)Block(0,.003f,6*i,66,.003f,.034f,0x10121b);
        foreach(int side in new[]{-1,1}){
            Block(0,3,side*23.4f,67,6,.8f,0x272636);
            Block(side*33.4f,3,0,.8f,6,48,0x292839);
            Block(0,1,side*22.975f,66,.18f,.03f,0xb24c30);
            Block(side*32.975f,1,0,.03f,.18f,46,0xb24c30);
            Block(0,.008f,side*20,63,.006f,.14f,0xe5ad5d);
            Block(side*30,.008f,0,.14f,.006f,40,0xe5ad5d);
            for(int j=-5;j<=5;j++){
                float x=j*6;
                Block(x,3.1f,side*23,.48f,6.2f,.65f,0x151825);
                Block(x,6.25f,side*23,.48f,.13f,.5f,0xff582a);
                Block(x,6,side*29,5,10+Mathf.Abs(j*7%9),5,0x191a27);
                Block(x,.01f,side*3,.95f,.01f,.09f,0xb5ae91);
            }
            for(int j=-3;j<=3;j++)Block(side*33,3.1f,j*6,.68f,6.2f,.5f,0x101925);
            for(int j=-1;j<=1;j++){
                Block(j*21,2.2f,side*22.68f,6.2f,4.4f,.25f,0x121927);
                for(int k=0;k<9;k++)Block(j*21,.3f+.45f*k,side*22.48f,6,.065f,.15f,0x343642);
                Block(j*21,4.6f,side*22.52f,4,.11f,.3f,0xff582a);
                Lamp(new Vector3(j*21,4,side*20),RGB(0xff3818),13,9);
            }
            for(int j=-1;j<=1;j+=2){
                Block(side*31,5,j*18,.3f,10,.3f,0x171b26);
                Block(side*31,10,j*18,3,.75f,.6f,0x4fffc1);
                Lamp(new Vector3(side*25,8,j*13),RGB(0x73bfff),28,12);
            }
        }
        var moon=new GameObject("Cold moon").AddComponent<Light>();
        moon.transform.SetParent(yard,false);moon.transform.localRotation=Quaternion.Euler(48,-30,0);
        moon.type=LightType.Directional;moon.color=RGB(0x9ac5ff);moon.intensity=.85f;moon.cullingMask=1<<YardLayer;
        Lamp(new Vector3(0,8,0),RGB(0xa6c9ff),28,14);
        gun=new GameObject("Carbine").transform;gun.SetParent(view.transform,false);
        void Gun(float x,float y,float z,float w,float h,float d,uint col)=>Part(gun,new Vector3(x,y,z),new Vector3(w,h,d),col);
        Gun(0,0,0,.107f,.125f,.48f,0x161e2a);
        Gun(0,.065f,0,.068f,.013f,.44f,0x546173);
        Gun(0,.11f,-.05f,.09f,.08f,.055f,0x0c111b);
        Gun(0,.11f,-.081f,.062f,.052f,.006f,0x284651);
        Gun(0,.11f,-.086f,.009f,.009f,.005f,0xff582a);
        Gun(0,.01f,.36f,.047f,.048f,.27f,0x151620);
        Gun(0,-.095f,.08f,.07f,.19f,.09f,0x313844);
        for(int i=0;i<8;i++)Gun(0,.02f,.05f+i*.026f,.115f,.075f,.012f,0x384459);
        Line(gun,new Vector3(-.34f,-.27f,-.22f),new Vector3(-.068f,-.065f,.13f),.11f,0x354038);
        Gun(-.055f,-.048f,.135f,.112f,.086f,.13f,0x25222b);
        flash=Part(gun,new Vector3(0,.015f,.52f),new Vector3(.14f,.14f,.25f),0xff582a,PrimitiveType.Sphere);
        for(int i=0;i<drops.Length;i++)drops[i]=Block(0,-1,0,.05f,.06f,.05f,i%2==0?0xe21222u:0x920817u);
        for(int i=0;i<pools.Length;i++)pools[i]=Part(yard,new Vector3(0,-1,0),new Vector3(.8f,.003f,.6f),0x710b17,PrimitiveType.Cylinder);
        LoadSoldiers();
        foreach(var t in yard.GetComponentsInChildren<Transform>(true))t.gameObject.layer=YardLayer;
    }
    void Restart(){
        game=new Horde();yaw=pitch=kick=hitFlash=0;
        foreach(var t in pools)t.localPosition=Vector3.down;
        foreach(var t in drops)t.gameObject.SetActive(false);
        System.Array.Clear(life,0,life.Length);
        DrawYard(0);
    }
    void Spray(Vector3 p){
        hitFlash=.16f;
        for(int i=0;i<14;i++){
            int slot=drop++%drops.Length;var t=drops[slot];
            t.gameObject.SetActive(true);t.localPosition=p;
            velocity[slot]=Random.insideUnitSphere*3.7f+Vector3.up*1.9f;
            life[slot]=.55f;
        }
        for(int i=0;i<4;i++){
            var t=pools[pool++%pools.Length];
            t.localPosition=new Vector3(p.x+Random.Range(-.34f,.34f),.015f+i*.001f,p.z+Random.Range(-.34f,.34f));
            float scale=1/(1+i*.55f);t.localScale=new Vector3(.7f*scale,.002f,.54f*scale);
        }
    }
    void DrawYard(float dt){
        view.transform.localPosition=Ground(game.player,1.58f);
        view.transform.localRotation=Quaternion.Euler(pitch,yaw,0);
        gun.localPosition=new Vector3(.18f,-.209f,.435f-kick*.045f);
        gun.localRotation=Quaternion.Euler(-kick*6,-5,0);
        flash.gameObject.SetActive(kick>.68f);
        for(int i=0;i<bodies.Length;i++){
            var b=bodies[i];bool active=i<game.crowd.Count;
            if(active!=b.gameObject.activeSelf)b.gameObject.SetActive(active);
            if(!active)continue;
            var z=game.crowd[i];var to=game.player-z.p;
            b.transform.localPosition=Ground(z.p);
            if(to.sqrMagnitude>.001f)b.transform.localRotation=Quaternion.LookRotation(Ground(to));
            b.sharedMesh=run[to.sqrMagnitude<100?0:1,((int)(game.seconds*z.speed*7)+z.id)%12];
        }
        for(int i=0;i<drops.Length;i++)if(life[i]>0){
            velocity[i]+=Vector3.down*12*dt;drops[i].localPosition+=velocity[i]*dt;life[i]-=dt;
            if(life[i]<=0||drops[i].localPosition.y<0){life[i]=0;drops[i].gameObject.SetActive(false);}
        }
    }
    void Fight(float dt,Vector2 move,bool firing,bool assist){
        if(game.lost)return;
        kick=Mathf.Max(0,kick-dt*11);hitFlash-=dt;
        if(assist && game.Nearest() is Horde.Walker z){
            var v=z.p-game.player;yaw=Mathf.Atan2(v.x,v.y)*Mathf.Rad2Deg;pitch=Mathf.Atan2(.38f,v.magnitude)*Mathf.Rad2Deg;
        }
        var dir=Quaternion.Euler(pitch,yaw,0)*Vector3.forward;
        if((assist||firing)&&game.Fire(dir,out var hit,out bool killed)){
            kick=1;shots.PlayOneShot(shots.clip);
            if(killed)Spray(hit);
        }
        var m=Quaternion.Euler(0,yaw,0)*Ground(move);
        for(float t=dt;t>0;t-=.015f)game.Step(Mathf.Min(t,.015f),new Vector2(m.x,m.z));
        DrawYard(dt);
    }
}
