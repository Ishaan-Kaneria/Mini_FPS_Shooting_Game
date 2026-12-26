using System;
using UnityEngine;

public sealed partial class SaloonSkin
{
    bool ready,raining;
    float dust=.12f,wet,tick,lastImpact=-5f;
    int dirtStage=-1,wetStage;
    readonly System.Collections.Generic.List<Vector3> positions=new System.Collections.Generic.List<Vector3>(80000);
    readonly System.Random scars=new System.Random(191);
    Texture2D finish,water;
    Color32[] soil,coat;
    readonly Color32[] beads=new Color32[256*256],lut=new Color32[256];
    readonly byte[] cuts=new byte[1024*1024];
    readonly System.Random random=new System.Random(508);
    readonly Vector3[] drops=new Vector3[465];
    void InitFinish(){
        soil=Read("soil.png",true).GetPixels32();
        coat=new Color32[soil.Length];
        finish=Own(new Texture2D(1024,1024,TextureFormat.RGBA32,true));
        finish.wrapMode=TextureWrapMode.Clamp;
        paint.SetTexture("_BaseMap",finish);
        paint.SetTextureOffset("_BaseMap",Vector2.zero);
        paint.SetTextureScale("_BaseMap",Vector2.one);
        water=Own(new Texture2D(256,256,TextureFormat.RGBA32,false));
        glass.SetTexture("_BaseMap",water);
        glass.SetColor("_BaseColor",Color.white);
        for(int j=0;j<drops.Length;j++)drops[j]=new Vector3(random.Next(256),random.Next(256),1+(float)Math.Pow(random.NextDouble(),4)*2);
        Recoat(); Rain(0);
    }
    void Recoat(){
        dirtStage=Mathf.RoundToInt(dust*16);
        for(int j=0;j<256;j++) {
            float d=j*dust;
            lut[j]=new Color32((byte)(255-d*.87f),(byte)(255-d*.98f),(byte)(255-d),255);
        }
        for(int j=0;j<soil.Length;j++)
            coat[j]=cuts[j]==0?lut[soil[j].r]:cuts[j]==1?new Color32(49,52,60,255):new Color32(252,235,210,255);
        wetStage=Mathf.RoundToInt(wet*4);
        // Small bead highlights follow paint UVs through dents. Fixed locations as the film evaporates.
        uint seed=927;
        for(int i=0;i<wetStage*1200;i++){
            seed=unchecked(1664525u*seed+1013904223u);
            int j=(int)(seed%1046528)+1024;
            if(cuts[j]!=0||cuts[j-1024]!=0)continue;
            coat[j]=new Color32(255,255,255,255);
            coat[j-1024]=new Color32(148,162,172,255);
        }
        paint.SetFloat("_Smoothness",Mathf.Lerp(.69f-.32f*dust,.94f,wet));
        finish.SetPixels32(coat);finish.Apply();
    }
    void Rain(float dt){
        var clear=horizon?new Color32(12,23,32,130):new Color32(14,22,23,51);
        Array.Fill(beads,clear);
        for(int i=0;i<(int)(wet*drops.Length);i++){
            var drop=drops[i];
            int r=(int)drop.z;
            drop.y=Mathf.Repeat(drop.y-dt*(r==1?.55f:7*r+car.Kmh*.26f),256);
            if(dt>0 && random.Next(64)==0){drop.x=random.Next(256);drop.y=random.Next(256);}
            drops[i]=drop;
            for(int y=-r;y<=r;y++)for(int x=-r;x<=r;x++){
                if(y*y+x*x>r*r)continue;
                int j=(((int)drop.y+y)&255)*256+(((int)drop.x+x)&255);
                beads[j]=x==0&&y==r?new Color32(219,239,255,132):
                    y<0?new Color32(96,126,144,98):new Color32(12,18,25,92);
            }
        }
        water.SetPixels32(beads);water.Apply(false);
        paint.SetFloat("_Smoothness",Mathf.Lerp(.69f-.32f*dust,.94f,wet));
    }
    void Update(){
        if(!ready || !player || player.Paused)return;
        if(GameInput.KeyPressed(KeyCode.F8)){
            raining=!raining;
            player.Toast(raining?"Saloon rain preview on":"Rain off · glass drying");
        }
        if(GameInput.KeyPressed(KeyCode.F9))
            player.Toast($"Dirt {dust:P0}   Wet {wet:P0}   Tyre wear FL / FR / RL / RR   {Wear(car.frontLeft)} / {Wear(car.frontRight)} / {Wear(car.rearLeft)} / {Wear(car.rearRight)}",4);
        tick+=Time.deltaTime;
        if(tick<.14f)return;
        float dt=Mathf.Min(.35f,tick);tick=0;
        float before=wet;
        wet=Mathf.MoveTowards(wet,raining?1:0,dt*(raining?.4f:.08f));
        bool rolling=false;
        foreach(var t in tyres)if(t.wheel.GetGroundHit(out var h)){
            rolling=true;
            float slip=Mathf.Abs(h.forwardSlip)+Mathf.Abs(h.sidewaysSlip);
            float metres=Mathf.Abs(t.wheel.rpm)*t.wheel.radius*2*Mathf.PI/60*dt;
            t.Set(t.wear+metres*(1+Mathf.Min(24,Mathf.Max(0,slip-.25f)*5))/20000);
        }
        float airborne=KesarWeather.Evaluate(KesarClock.Instance?KesarClock.Instance.HourOfDay:12).groundDust;
        float travel=rolling?car.Kmh/3.6f*dt:0;
        dust=Mathf.Clamp01(dust+travel*(.25f+airborne)*(1-wet)/1650-(raining?.008f*dt:0));
        if(Mathf.RoundToInt(dust*16)!=dirtStage || Mathf.RoundToInt(wet*4)!=wetStage)Recoat();
        if(wet>0||before>0)Rain(dt);
    }
    string Wear(WheelCollider w)=>tyres.Find(t=>t.wheel==w).wear.ToString("P0");
    // Scratches come from the damage authority (VehicleDamage.Impacted, 2026-12-26): one reading of each collision for every kind of damage.
    // Without it (another car), the skin reads its own contacts as before.
    VehicleDamage damage;
    void OnEnable(){damage=GetComponent<VehicleDamage>();if(damage)damage.Impacted+=OnImpact;}
    void OnDisable(){if(damage)damage.Impacted-=OnImpact;}
    void OnImpact(VehicleDamage.Impact hit){
        if(!ready || Time.time-lastImpact<.12f)return;
        Scratch(hit.point,transform.InverseTransformDirection(hit.relative));lastImpact=Time.time;
    }
    void OnCollisionEnter(Collision c)=>Contact(c);
    void OnCollisionStay(Collision c)=>Contact(c);
    void Contact(Collision c){
        if(damage)return;
        if(!ready || c.contactCount==0 || Time.time-lastImpact<.12f || c.relativeVelocity.sqrMagnitude<2.25f)return;
        for(int i=0;i<c.contactCount;i++){
            var hit=c.GetContact(i);
            if(hit.normal.y>.85f)continue;
            var local=transform.InverseTransformDirection(c.relativeVelocity);
            Scratch(hit.point,local);
            lastImpact=Time.time;break;
        }
    }
    // Use the actual deformed near mesh. A projected scratch stays inside its own UV island.
    int Scratch(Vector3 world,Vector3 motion){
        float best=float.MaxValue;
        Vector2 uv=default;
        foreach(var s in painted){
            var f=s.filter;
            var local=f.transform.InverseTransformPoint(world);
            var v=positions; f.sharedMesh.GetVertices(v);
            var tri=s.triangles;
            for(int i=0;i<tri.Length;i+=3){
                int a=tri[i],b=tri[i+1],c=tri[i+2];
                var ab=v[b]-v[a];var ac=v[c]-v[a];var ap=local-v[a];
                float x1=ab.sqrMagnitude,x2=Vector3.Dot(ab,ac),x3=ac.sqrMagnitude;
                float det=x1*x3-x2*x2;
                if(det<=1e-14f)continue;
                float u=Vector3.Dot(ap,ab),w=Vector3.Dot(ap,ac);
                float l=Mathf.Clamp01((u*x3-w*x2)/det),m=Mathf.Clamp01((w*x1-u*x2)/det);
                if(l+m>1){m=Mathf.Clamp01(Vector3.Dot(local-v[b],v[c]-v[b])/(v[c]-v[b]).sqrMagnitude);l=1-m;}
                float dist=(ap-l*ab-m*ac).sqrMagnitude;
                if(dist>=best)continue;
                best=dist;uv=s.uv[a]*(1-l-m)+l*s.uv[b]+m*s.uv[c];
            }
        }
        if(best>.65f*.65f)return -1;
        int x=(int)(uv.x*1024),y=(int)(uv.y*1024),row=y/256;
        int part=row==2?x/512:0;
        float speed=motion.magnitude;
        float slope=Mathf.Clamp(motion.y/Mathf.Max(1,Mathf.Abs(row==2?motion.x:motion.z)),-.6f,.6f);
        int reach=Mathf.Clamp((int)(speed*1.8f),6,68);
        for(int k=0;k<Mathf.Clamp((int)(speed*.45f),2,12);k++){
            float arc=(float)scars.NextDouble()*.13f-.065f;
            int offset=scars.Next(-reach/4,reach/4+1);
            int left=-scars.Next(2,reach),right=scars.Next(2,reach);
            for(int a=left;a<right;a++){
                int xx=x+a,yy=y+offset+(int)(a*(slope+arc)+1.4f*Mathf.Sin(.085f*a+k*.26f));
                if(xx<0||xx>=1024||yy<1||yy>=1024||yy/256!=row||(row==2&&xx/512!=part)||yy%256==0)continue;
                if(scars.Next(10)==0)continue;
                cuts[yy*1024+xx]=1;cuts[(yy-1)*1024+xx]=2;
            }
        }
        Recoat();return row;
    }
    void SelfTest(){
        int a=Scratch(transform.TransformPoint(.91f,.65f,0),Vector3.forward*12);
        int b=Scratch(transform.TransformPoint(-.91f,.65f,0),Vector3.forward*12);
        int front=Scratch(transform.TransformPoint(0,.67f,2.36f),Vector3.forward*16);
        wet=1;Rain(.2f);dust=.9f;Recoat();
        tyres[0].Set(.95f);
        bool ok=a==1&&b==0&&front==2&&tyres[0].stage==7&&tyres[1].stage==0&&Array.Exists(beads,c=>c.a>90)&&Array.Exists(cuts,c=>c>0);
        Debug.Log($"[SaloonV2] check sides {a}/{b} front {front} result {ok}");
        Application.Quit(ok?0:2);
    }
}
