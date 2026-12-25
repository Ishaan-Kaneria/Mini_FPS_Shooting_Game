using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(120)]
public sealed partial class LocalPlay : MonoBehaviour, KesarInteract.ISource
{
    KesarPlayer player;
    Transform court,ball,cabinet;
    readonly HoopShot shot=new HoopShot();
    float charge=.6f, cooldown, retry;
    readonly HoopShot preview=new HoopShot();
    bool onCourt,held,flying,charging,jumping;
    int baskets,attempts,streak;
    Horde game;
    readonly List<Canvas> hidden=new List<Canvas>();
    readonly Dictionary<uint,Material> materials=new Dictionary<uint,Material>();
    static Color RGB(uint c)=>new Color32((byte)(c>>16),(byte)(c>>8),(byte)c,255);
    static bool Key(KeyCode key)=>GameInput.KeyPressed(key);
    static bool Down(KeyCode key)=>GameInput.KeyHeld(key);
    void Awake(){player=GetComponent<KesarPlayer>();Debug.Log("[LocalPlay] traffic / hoops / last signal loaded");}
    public void Gather(KesarInteract who,List<KesarInteract.Candidate> into){
        if(!cabinet || DrivableCar.Driving || game!=null)return;
        var eye=player.eye.transform;
        var delta=cabinet.TransformPoint(0,1.4f,-.42f)-eye.position;
        if(delta.magnitude>2.3f || Vector3.Dot(eye.forward,delta.normalized)<.55f ||
           Physics.Raycast(eye.position,delta.normalized,delta.magnitude,~0,QueryTriggerInteraction.Ignore))return;
        into.Add(new KesarInteract.Candidate{kind=KesarInteract.Kind.Hint,priority=22,visible=true,inReach=true,
            target="arcade/lastsignal",distance=delta.magnitude,prompt="Play Last Signal",act=()=>Arcade(true)});
    }
    Transform Part(Transform parent,Vector3 pos,Vector3 size,uint color,PrimitiveType kind=PrimitiveType.Cube,bool solid=false){
        var g=GameObject.CreatePrimitive(kind); var t=g.transform;
        t.SetParent(parent,false); t.localPosition=pos;t.localScale=size;
        if(!solid && g.TryGetComponent<Collider>(out var c)){c.enabled=false;Destroy(c);}
        if(!materials.TryGetValue(color,out var mat)){
            var shader=Shader.Find("Universal Render Pipeline/Lit")??Shader.Find("Universal Render Pipeline/Simple Lit")??Shader.Find("Universal Render Pipeline/Unlit");
            mat=new Material(shader){color=RGB(color)};
            if(mat.HasProperty("_Smoothness"))mat.SetFloat("_Smoothness",.22f);
            if(color==0x4fffc1 || color==0xff582a){
                mat.EnableKeyword("_EMISSION");mat.SetColor("_EmissionColor",RGB(color)*.68f);
            }
            materials.Add(color,mat);
        }
        g.GetComponent<Renderer>().sharedMaterial=mat;return t;
    }
    void Line(Transform root,Vector3 a,Vector3 b,float width,uint color){
        var t=Part(root,(a+b)*.5f,new Vector3(width,width,(a-b).magnitude+width*.32f),color);
        t.localRotation=Quaternion.LookRotation(b-a);
    }
    void Ring(Transform root,Vector3 center,float radius,float width,uint color,int sides=24){
        Vector3 At(int i){float a=i*2*Mathf.PI/sides;return center+radius*new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));}
        for(int i=0;i<sides;i++)Line(root,At(i),At(i+1),width,color);
    }
    void BuildCourt(Vector3 at){
        court=new GameObject("Kesar | Pol court").transform;
        court.SetPositionAndRotation(at+Vector3.up*.085f,Quaternion.Euler(0,10.787f,0));
        void Box(float x,float y,float z,float w,float h,float l,uint col,bool solid=false)
            =>Part(court,new Vector3(x,y,z),new Vector3(w,h,l),col,PrimitiveType.Cube,solid);
        const uint white=0xfff0ca;
        Box(0,-.09f,0,16,.18f,10.8f,0x226267,true);
        Box(0,.005f,1.37f,3.6f,.01f,6.04f,0xc96137);
        for(int k=-1;k<=1;k+=2){
            Box(0,.022f,k*4.45f,14,.016f,.06f,white);
            Box(k*7,.022f,0,.06f,.016f,8.9f,white);
            Box(k*1.8f,.022f,1.4f,.055f,.016f,6,white);
        }
        Box(0,.022f,-1.65f,3.6f,.016f,.06f,white);
        Ring(court,new Vector3(0,.028f,-1.65f),1.8f,.035f,white,40);
        Ring(court,new Vector3(0,.025f,-1.65f),.28f,.032f,0x4fffc1);
        for(int i=0;i<56;i++){
            float a=i*Mathf.PI/56,b=(i+1)*Mathf.PI/56;
            Vector3 Arc(float q)=>new Vector3(Mathf.Cos(q)*6.1f,.025f,2.875f-6.1f*Mathf.Sin(q));
            Line(court,Arc(a),Arc(b),.04f,white);
        }
        foreach(int side in new[]{-1,1}){
            Box(side*6.1f,.025f,3.66f,.04f,.015f,1.57f,white);
            for(int j=0;j<5;j++)Box(side*1.94f,.025f,-.8f+j*.95f,.23f,.012f,.044f,white);
            Line(court,new Vector3(0,2.78f,4.3f),new Vector3(.6f*side,3.42f,3.43f),.064f,0x192b40);
            Box(side*7.38f,2.2f,4.8f,.11f,4.4f,.11f,0x192b40);
            Box(side*7.38f,4.45f,4.8f,.87f,.13f,.35f,0x4fffc1);
        }
        Ring(court,HoopShot.Rim-Vector3.up*.37f,.15f,.01f,white,16);
        Ring(court,HoopShot.Rim-Vector3.up*.18f,.19f,.01f,white,16);
        Box(0,1.8f,4.3f,.14f,3.6f,.14f,0x192b40,true);
        Box(0,.68f,4.3f,.32f,1.36f,.32f,0xd44229);
        Box(0,3.5f,3.85f,.13f,.12f,.95f,0x192b40);
        Box(0,3.48f,3.36f,1.86f,1.14f,.1f,0x10263a);
        Box(0,3.48f,3.3f,1.78f,1.05f,.03f,white);
        foreach(float x in new[]{-.3f,.3f}) Box(x,3.3f,3.275f,.04f,.48f,.02f,0xc54321);
        foreach(float y in new[]{3.06f,3.54f}) Box(0,y,3.275f,.64f,.04f,.02f,0xc54321);
        Box(0,3.05f,3.2f,.18f,.065f,.19f,0xff582a);
        Ring(court,HoopShot.Rim,.24f,.029f,0xff582a);
        for(int i=0;i<12;i++){
            var r=Quaternion.Euler(0,i*30,0);
            foreach(int k in new[]{-1,1})Line(court,HoopShot.Rim+r*Vector3.forward*.23f,
                HoopShot.Rim+r*new Vector3(.105f*k,-.37f,.11f),.009f,white);
        }
        ball=new GameObject("Match ball").transform;ball.SetParent(court,false);
        Part(ball,Vector3.zero,Vector3.one*.24f,0xf16a19,PrimitiveType.Sphere);
        foreach(var angle in new[]{Vector3.zero,Vector3.right*90,Vector3.forward*90}){
            var seam=new GameObject("Seam").transform;seam.SetParent(ball,false);seam.localEulerAngles=angle;
            Ring(seam,Vector3.zero,.12f,.005f,0x291817,16);
        }
        ResetBall();Debug.Log("[LocalPlay] court "+WorldStreamer.ToTrue(court.position));
    }
    void Cabinet(Vector3 at){
        cabinet=new GameObject("Last Signal | Cabinet").transform;
        cabinet.SetPositionAndRotation(at,Quaternion.Euler(0,11,0));
        void C(float x,float y,float z,float w,float h,float d,uint col,bool solid=false)
            =>Part(cabinet,new Vector3(x,y,z),new Vector3(w,h,d),col,PrimitiveType.Cube,solid);
        C(0,.93f,0,.88f,1.86f,.65f,0x101934,true);
        C(0,1.43f,-.34f,.69f,.5f,.04f,0x153847);
        C(0,1.8f,-.37f,.83f,.09f,.15f,0x4fffc1);
        C(0,1.43f,-.38f,.33f,.31f,.02f,0x4fffc1);
        foreach(float x in new[]{-.08f,.08f})C(x,1.47f,-.4f,.055f,.06f,.02f,0x101934);
        C(0,1.35f,-.4f,.13f,.04f,.02f,0x101934);
        C(0,1.01f,-.44f,.87f,.12f,.35f,0x9954c0);
        C(-.24f,1.12f,-.48f,.035f,.15f,.035f,0xc0ddff);
        Part(cabinet,new Vector3(-.24f,1.21f,-.48f),Vector3.one*.09f,0xff582a,PrimitiveType.Sphere);
        foreach(float x in new[]{.12f,.25f})C(x,1.09f,-.48f,.08f,.04f,.08f,0x4fffc1);
    }
    void ResetBall(){
        charging=flying=false; held=true;
        ball.localPosition=new Vector3(0,.13f,-1.65f);
    }
    void Launch(HoopShot target){
        var forward=court.InverseTransformDirection(player.eye.transform.forward);
        var feet=court.InverseTransformPoint(transform.position);
        target.Fire(feet+Vector3.up*1.7f,forward,charge);
    }
    void Shoot(){
        Launch(shot);
        attempts++;flying=true;held=charging=false;
    }
    void Hoops(){
        var feet=court.InverseTransformPoint(transform.position);
        onCourt=!DrivableCar.Driving && Mathf.Abs(feet.x)<8 && Mathf.Abs(feet.z)<5.4f && Mathf.Abs(feet.y)<2;
        if(!onCourt){if(held||flying){ResetBall();held=false;}return;}
        if(Key(KeyCode.G) && !flying){ResetBall();}
        if(flying){
            bool was=shot.made;
            shot.Step(Time.deltaTime);
            ball.localPosition=shot.p;ball.Rotate(360*Time.deltaTime,0,0);
            if(!was && shot.made){baskets++;streak++;player.Toast("Basket!   +2    /    Streak "+streak,1.4f);}
            if(shot.age>2.45f){if(!shot.made)streak=0;ResetBall();}
        }else if(held){
            var eye=player.eye.transform;
            ball.position=eye.TransformPoint(.26f,-.24f,.6f);
            if(Down(KeyCode.F)){
                if(!charging){cooldown=Time.time;charging=true;}
                charge=Mathf.PingPong((Time.time-cooldown)*.62f,1);
            }else if(charging || Key(KeyCode.Mouse0)){
                Shoot();
            }else{
                float scroll=Mouse.current==null?0:Mouse.current.scroll.ReadValue().y;
                charge=Mathf.Clamp01(charge+(scroll==0?0:.01f*Mathf.Sign(scroll))+(Key(KeyCode.Equals)?.01f:0)-(Key(KeyCode.Minus)?.01f:0));
            }
        }
    }
    void Arcade(bool enter){
        if(enter){
            if(!yard)BuildYard();
            yard.gameObject.SetActive(true);Night(true);
            player.eye.enabled=false;
            Restart();
            foreach(var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))if(c.enabled){hidden.Add(c);c.enabled=false;}
            player.Pause(true);player.ScreenShown=false;
            Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;
        }else{
            Night(false);yard.gameObject.SetActive(false);player.eye.enabled=true;game=null;player.Pause(false);player.ScreenShown=true;
            foreach(var c in hidden)if(c)c.enabled=true;
            hidden.Clear();
        }
    }
    void Update(){
        if(game!=null){
            if(!player.Paused||Key(KeyCode.F8)){Arcade(false);return;}
            if(Key(KeyCode.R))Restart();
            var move=new Vector2((Down(KeyCode.D)?1:0)-(Down(KeyCode.A)?1:0),(Down(KeyCode.S)?1:0)-(Down(KeyCode.W)?1:0));
            var mouse=Mouse.current;
            float dt=Mathf.Min(.1f,Time.unscaledDeltaTime);
            var delta=mouse==null?Vector2.zero:mouse.delta.ReadValue();
            yaw+=delta.x*.115f+((Down(KeyCode.RightArrow)?1:0)-(Down(KeyCode.LeftArrow)?1:0))*dt*135;
            pitch=Mathf.Clamp(pitch-delta.y*.115f+((Down(KeyCode.DownArrow)?1:0)-(Down(KeyCode.UpArrow)?1:0))*dt*80,-73,73);
            Fight(dt,move,mouse!=null&&mouse.leftButton.isPressed,Down(KeyCode.Space));
            return;
        }
        if(player.Paused||!KesarWorld.Instance||KesarSave.Placing||!WorldStreamer.Instance||WorldStreamer.Instance.Holding)return;
        if(!DrivableCar.Driving){
            if(Key(KeyCode.F8)){Arcade(true);return;}
            if(Key(KeyCode.F7)){
                jumping=true;
                if(!court)KesarWorld.Instance.Stand(new Vector3(-4250.735f,142,1373.48f),10.787f);
            }
        }
        if(Time.time>=retry){
            retry=Time.time+.75f;
            if(!court && Road(Local(new Vector2(-4250.426f,1375.097f)),out var p))BuildCourt(p);
            if(!cabinet && Road(Local(new Vector2(-4235.88f,1373.4f)),out var c))Cabinet(c);
        }
        if(jumping && court){
            jumping=false;KesarWorld.Instance.Stand(WorldStreamer.ToTrue(court.TransformPoint(0,.09f,-1.65f)),10.787f);
            var motor=GetComponent<PlayerMotor>();
            motor.TurnBy(new Vector2(0,motor.InvertLook?-24:24));
            charge=.6f;ResetBall();
        }
        if(court)Hoops();
        Traffic();
    }
}
