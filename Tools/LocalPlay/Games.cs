using System.Collections.Generic;
using UnityEngine;

public class HoopShot
{
    public static readonly Vector3 Rim = new Vector3(0,3.05f,2.875f);
    public Vector3 p,v;
    public float age;
    public bool made;
    public static float Target(float distance)=>Mathf.Clamp(.6f+(distance-4.525f)*.065f,.24f,.94f);
    public void Fire(Vector3 at, Vector3 aim, float power)
    {
        age=0; made=false; p=at;
        aim.y=0;
        var d=Rim-at;
        float height=d.y;
        d.y=0;
        float time=.76f+.054f*d.magnitude;
        v=aim.normalized*((d.magnitude+(power-Target(d.magnitude))*2.9f)/time)
          +Vector3.up*(height/time+4.905f*time);
    }
    public void Step(float dt)
    {
        while(dt>0){
            float t=Mathf.Min(dt,1f/180);
            dt-=t; age+=t;
            var old=p;
            p+=v*t-Vector3.up*(4.905f*t*t);
            v.y-=9.81f*t;
            if(p.z>3.16f && old.z<=3.16f && Mathf.Abs(p.x)<1.02f && p.y>2.85f && p.y<4.13f){
                p.z=3.16f; v.z*=-.67f;
            }
            var delta=p-Rim; delta.y=0;
            if(!made && old.y>Rim.y && p.y<=Rim.y && delta.magnitude<.106f) made=true;
            var n=p-(Rim+delta.normalized*.24f);
            if(n.magnitude<.134f && Vector3.Dot(v,n)<0) v-=1.58f*Vector3.Project(v,n);
            if(p.y<.12f){p.y=.12f; v.y=Mathf.Abs(v.y)*.62f; v.x*=.82f; v.z*=.82f;}
            if(Mathf.Abs(p.x)>7.8f){p.x=Mathf.Sign(p.x)*7.8f; v.x*=-.6f;}
            if(Mathf.Abs(p.z)>5.2f){p.z=Mathf.Sign(p.z)*5.2f; v.z*=-.6f;}
        }
    }
}

public sealed class Horde
{
    public sealed class Walker {public Vector2 p; public float speed;public int id;}
    public readonly List<Walker> crowd=new List<Walker>();
    public Vector2 player;
    public int wave=1,kills;
    public float seconds,rest;
    public bool lost;
    public const int Limit=72;
    int remaining,seq;
    float spawnTimer,fireTimer;
    public Horde(){Begin();}
    void Begin(){
        remaining=18+wave*6;
        int first=Mathf.Min(remaining/2,18);for(int i=0;i<first;i++)Spawn();
    }
    void Spawn(){
        int id=seq++;
        float lane=((id*37)%97)/96f*2-1;
        var p=id==0?new Vector2(0,20):new Vector2(lane*30,21);
        if(id%4==1)p=new Vector2(-32,lane*19);
        if(id%4==2)p=new Vector2(32,lane*19);
        if(id%4==3)p=new Vector2(lane*30,-21);
        if((p-player).sqrMagnitude<169)p=-p;
        crowd.Add(new Walker{p=p,id=id,speed=Mathf.Min(5f,1.52f+wave*.22f+(id%5)*.19f)});
        remaining--;
    }
    public Walker Nearest(){
        Walker best=null;float min=float.MaxValue;
        foreach(var z in crowd){float d=(player-z.p).sqrMagnitude;if(d<min){min=d;best=z;}}
        return best;
    }
    public bool Fire(Vector3 ray,out Vector3 hit,out bool killed){
        hit=default;killed=false;
        if(lost||fireTimer>0)return false;
        fireTimer=.105f;
        var aim=new Vector2(ray.x,ray.z).normalized;
        Walker victim=null;float nearest=100;
        foreach(var z in crowd){
            var d=z.p-player;float t=Vector2.Dot(aim,d);
            if(t<=0 || t>=nearest)continue;
            float y=1.58f+t*ray.y/Mathf.Max(.001f,new Vector2(ray.x,ray.z).magnitude);
            if(y<0||y>1.87f||(d-aim*t).sqrMagnitude>(y>1.55f?.055f:.135f))continue;
            nearest=t;victim=z;hit=new Vector3(z.p.x,y,z.p.y);
        }
        if(victim!=null){crowd.Remove(victim);kills++;killed=true;}
        return true;
    }
    public void Step(float dt,Vector2 move){
        if(lost)return;
        seconds+=dt;spawnTimer-=dt;fireTimer-=dt;
        player+=Vector2.ClampMagnitude(move,1)*6.35f*dt;
        player.x=Mathf.Clamp(player.x,-32.2f,32.2f);player.y=Mathf.Clamp(player.y,-22.2f,22.2f);
        if(remaining>0 && spawnTimer<=0 && crowd.Count<Limit){Spawn();spawnTimer=Mathf.Max(.10f,.42f-wave*.035f);}
        if(remaining==0 && crowd.Count==0){rest+=dt;if(rest>2){wave++;rest=0;Begin();}return;}
        for(int i=0;i<crowd.Count;i++){
            var z=crowd[i];var d=player-z.p;
            if(d.sqrMagnitude<.66f*.66f){lost=true;return;}
            z.p+=d.normalized*z.speed*dt;
            for(int j=0;j<i;j++){
                var other=crowd[j];var v=z.p-other.p;
                if(v.sqrMagnitude>=.49f)continue;
                var shift=v.normalized*((.7f-v.magnitude)*.5f);
                z.p+=shift;other.p-=shift;
            }
            z.p.x=Mathf.Clamp(z.p.x,-32.5f,32.5f);z.p.y=Mathf.Clamp(z.p.y,-22.5f,22.5f);
        }
    }
}
