using UnityEngine;
using System.Collections.Generic;

public sealed partial class LocalPlay
{
    sealed class Route
    {
        public Vector2 a,b;
        public DrivableCar car;
        public KesarCarBrain driver;
        public Route(float x,float z,float u,float w){a=new Vector2(x,z);b=new Vector2(u,w);}
    }
    readonly Route[] roads={
        new Route(-4380,1471,-4050,1471), new Route(-4036,1465,-4265,1465),
        new Route(-4411,1130,-4411,1440), new Route(-4405,1440,-4405,1130),
        new Route(-4578,1103,-3945,1103), new Route(-3945,1093,-4578,1093),
        new Route(-4007.5f,1130,-4007.5f,1440), new Route(-4000.5f,1440,-4000.5f,1130),
        new Route(-4578,920.5f,-4035,920.5f), new Route(-4035,915.5f,-4578,915.5f)
    };
    DrivableCar template;
    float trafficTick;
    int serial;
    static Vector3 Local(Vector2 p)=>WorldStreamer.ToLocal(new Vector3(p.x,142,p.y));
    static bool Road(Vector3 at,out Vector3 hit){
        hit=default;
        if(!Physics.Raycast(at+Vector3.up*6,Vector3.down,out var h,22,~0,QueryTriggerInteraction.Ignore)
           ||h.normal.y<.92f || h.rigidbody || h.collider.GetComponentInParent<KesarCitizen>())return false;
        hit=h.point;return true;
    }
    bool InSight(Vector3 at){
        Camera cam=Camera.main;
        if(!cam) cam=player.eye;
        if(!cam)return true;
        var q=cam.WorldToViewportPoint(at+Vector3.up);
        return q.z>0 && q.x>-.15f && q.x<1.15f && q.y>-.15f && q.y<1.15f;
    }
    bool Loaded(Vector3 local){
        var stream=WorldStreamer.Instance;
        var pos=WorldStreamer.ToTrue(local);
        foreach(var tile in stream.tiles)if(tile.Contains(pos))return stream.IsLoaded(tile.scene);
        return false;
    }
    Vector2 Drive(Route r){
        var car=r.car;
        var move=r.driver.Move();
        var relative=car.transform.InverseTransformPoint(transform.position);
        float speed=car.ForwardSpeed;
        if(!DrivableCar.Driving && Mathf.Abs(relative.x)<1.9f && relative.z>0 && relative.z<5+speed*.45f+speed*speed/7)
            return new Vector2(0,speed>.3f?-1:0);
        return move;
    }
    void Seat(Transform root,Vector3 eye){
        Part(root,eye-Vector3.up*.35f,new Vector3(.4f,.43f,.23f),0x25536b,PrimitiveType.Sphere);
        Part(root,eye,new Vector3(.19f,.24f,.2f),0x98573b,PrimitiveType.Sphere);
        Part(root,eye+new Vector3(0,.07f,-.02f),new Vector3(.204f,.128f,.197f),0x241d22,PrimitiveType.Sphere);
        foreach(float k in new[]{-1f,1f}){
            var elbow=eye+new Vector3(.21f*k,-.4f,.16f);
            Line(root,eye+new Vector3(.15f*k,-.23f,0),elbow,.084f,0x25536b);
            Line(root,elbow,eye+new Vector3(.135f*k,-.27f,.38f),.067f,0x98573b);
        }
    }
    void Traffic(){
        if(!template){
            if(DrivableCar.All.Count==0||DrivableCar.Driving)return;
            var holder=new GameObject("Local fleet source"); holder.SetActive(false);
            template=Instantiate(DrivableCar.All[0],holder.transform);
            template.name="City saloon";
            template.gameObject.SetActive(false);
        }
        Vector3 here=DrivableCar.Driving?DrivableCar.Driving.transform.position:transform.position;
        foreach(var r in roads){
            if(!r.car)continue;
            var t=r.car.transform;
            float distance=Vector3.Distance(here,t.position);
            if((distance>235 || r.driver.Arrived || r.driver.Blocked || r.car.Wrecked) && distance>38 && !InSight(t.position)){
                Destroy(r.car.gameObject); r.car=null;continue;
            }
            // Hold the simulation if streaming has taken away the road ahead.
            var ahead=t.position+t.forward*6;
            if(!Loaded(t.position) || !Loaded(ahead) || !Physics.Raycast(ahead+Vector3.up*2,Vector3.down,8)){
                r.car.aiDriver=null; r.car.Body.isKinematic=true;
            }else if(r.car.aiDriver==null)r.car.aiDriver=()=>Drive(r);
        }
        if(Time.time<trafficTick || DrivableCar.All.Count>=5)return;
        trafficTick=Time.time+.55f;
        foreach(var r in roads){
            if(r.car)continue;
            var a=Local(r.a);var d=(Local(r.b)-a).normalized;
            float len=Vector2.Distance(r.a,r.b);
            float offset=Mathf.Clamp(Vector3.Dot(here-a,d)-105,0,len-85);
            a+=d*offset;
            float dist=Vector3.Distance(here,a);
            if(dist>182||dist<42||InSight(a)||!Loaded(a)||!Road(a,out var floor)||!Road(a+d*10,out _))continue;
            var rot=Quaternion.LookRotation(d);
            if(Physics.CheckBox(floor+Vector3.up*1.25f,new Vector3(1.45f,.94f,5),rot,~0,QueryTriggerInteraction.Ignore))continue;
            var car=Instantiate(template,floor+Vector3.up*.5f,rot);
            car.name="Local traffic "+(++serial);
            r.car=car;
            car.gameObject.SetActive(true);
            var owner=car.gameObject.AddComponent<LocalPaint>();
            var look=car.GetComponent<CarLook>();
            if(look)Seat(car.transform,look.seatEye);
            if(look && look.painted!=null && look.painted.Length>0 && look.painted[0]){
                var paint=new Material(look.painted[0].sharedMaterial);
                paint.color=new[]{new Color(.24f,.54f,.6f),new Color(.75f,.19f,.1f),new Color(.88f,.82f,.67f),new Color(.22f,.29f,.48f)}[serial%4];
                look.fixedPaint=false;look.SetPaint(paint);
                owner.paint=paint;
            }
            r.driver=new KesarCarBrain(car,new List<Vector2>{r.a+(r.b-r.a).normalized*offset,r.b}){backOffAfter=float.MaxValue};
            car.aiDriver=()=>Drive(r);
            Debug.Log("[LocalPlay] traffic "+car.name+" on "+r.a+" -> "+r.b);
            break;
        }
    }
}
public sealed class LocalPaint:MonoBehaviour{
    public Material paint;
    void OnDestroy(){if(paint)Destroy(paint);}
}
