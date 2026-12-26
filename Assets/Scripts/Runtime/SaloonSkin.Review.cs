using System.Collections;
using System.IO;
using UnityEngine;

public sealed partial class SaloonSkin {
    // Only reached via check.sh photos. The demo, lights, camera and damage use a throwaway profile.
    IEnumerator Review(string folder){
        Application.targetFrameRate=10;
        foreach(var c in Camera.allCameras)c.enabled=false;
        var eye=new GameObject("Car inspection").AddComponent<Camera>();
        eye.nearClipPlane=.025f;eye.farClipPlane=120;
        eye.clearFlags=CameraClearFlags.SolidColor;
        eye.backgroundColor=new Color(.58f,.61f,.64f);
        var buffer=new RenderTexture(960,540,24);
        eye.targetTexture=buffer;
        eye.transform.SetParent(transform,false);
        var light=new GameObject("Inspection light").AddComponent<Light>();
        light.type=LightType.Directional;light.intensity=1.8f;
        light.transform.rotation=transform.rotation*Quaternion.Euler(40,155,0);
        RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight=Color.gray;
        yield return null;
        for(int i=0;i<(horizon?4:3);i++){
            if(!horizon && i==2){
                dust=.94f;wet=.84f;Rain(.15f);
                Scratch(transform.TransformPoint(.9f,.7f,.2f),transform.InverseTransformDirection(transform.forward)*18);
            }
            var pos=i==0?new Vector3(4.1f,1.7f,5.45f):i==1?new Vector3(.18f,1.23f,-.24f):new Vector3(3.3f,.94f,1.6f);
            var target=i==1?new Vector3(.08f,.82f,.63f):new Vector3(0,.72f,0);
            eye.fieldOfView=i==1?60:28;
            if(horizon){
                pos=new[]{new Vector3(4.15f,1.55f,5.35f),new Vector3(6.55f,1.14f,0),new Vector3(-4.35f,1.55f,-5.35f),new Vector3(.22f,1.1f,5.3f)}[i];
                target=new Vector3(0,.7f,0);eye.fieldOfView=i==3?22:28;
            }
            eye.transform.localPosition=pos;
            eye.transform.localRotation=Quaternion.LookRotation(target-pos);
            yield return null;yield return null;
            RenderTexture.active=buffer;
            var tex=new Texture2D(960,540,TextureFormat.RGB24,false);
            tex.ReadPixels(new Rect(0,0,960,540),0,0);tex.Apply();
            File.WriteAllBytes(Path.Combine(folder,"review"+i+".png"),tex.EncodeToPNG());
            RenderTexture.active=null;Destroy(tex);
        }
        Debug.Log("[SaloonV2] photos result True");
        Application.Quit();
    }
}
