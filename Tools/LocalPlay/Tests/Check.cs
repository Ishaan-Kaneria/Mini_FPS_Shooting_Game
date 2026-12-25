using UnityEngine;
class Check {
    static void Test(bool ok,string name){if(!ok)throw new System.Exception(name);System.Console.WriteLine("PASS "+name);}
    static void Main(){
        foreach(int fps in new[]{15,30,60}){
            var ball=new HoopShot();
            foreach(float power in new[]{.6f,.15f,1f}){
                ball.Fire(new Vector3(0,1.7f,-1.65f),Vector3.forward,power);
                while(ball.age<2)ball.Step(1f/fps);
                Test(ball.made==(power==.6f),"shot "+power+" @"+fps);
            }
            ball.Fire(new Vector3(0,1.7f,-1.65f),Vector3.right,.6f);
            ball.Step(2f);Test(!ball.made,"side miss "+fps);
        }
        foreach(float d in new[]{2.5f,4.525f,6.8f}){
            var a=new HoopShot();var b=new HoopShot();
            var at=new Vector3(0,1.7f,HoopShot.Rim.z-d);
            a.Fire(at,Vector3.forward,HoopShot.Target(d));b.Fire(at,Vector3.forward,HoopShot.Target(d));
            for(int i=0;i<38;i++)a.Step(.043f);
            for(int i=0;i<90;i++)b.Step(1/60f);
            Test(a.made && a.made==b.made,"preview matches throw "+d);
        }
        var h=new Horde();
        Test(h.crowd.Count>=10,"opening crowd");
        Test(h.Fire(Vector3.forward,out _,out bool hit)&&hit&&h.kills==1,"straight shot");
        Test(!h.Fire(Vector3.forward,out _,out _),"rate limit");
        for(int i=0;i<2000;i++){
            h.Step(.01f,Vector2.zero);
            var z=h.Nearest();if(z==null)continue;
            h.Fire(new Vector3(z.p.x,0,z.p.y).normalized,out _,out _);
        }
        Test(h.wave>=2 && !h.lost,"wave advance");
        h=new Horde();
        h.crowd[0].p=new Vector2(0,.5f); h.Step(.01f,Vector2.zero);
        Test(h.lost && !h.Fire(Vector3.forward,out _,out _),"first touch ends round");
        h=new Horde();for(int i=0;i<1500;i++)h.Step(.01f,Vector2.right);
        Test(Mathf.Abs(h.player.x)<=32.2f && h.lost,"enclosed ground");
        h=new Horde();Test(h.kills==0 && !h.lost && h.wave==1,"restart");
    }
}
