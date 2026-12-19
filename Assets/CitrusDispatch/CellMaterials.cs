using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;

namespace CitrusDispatch
{
    // Only remap this instance. Do not edit source materials or change project graphics settings.
    public sealed class CellMaterials : MonoBehaviour
    {
        readonly Dictionary<Material,Material> copies = new Dictionary<Material,Material>();
        void Awake(){
            if(!GraphicsSettings.currentRenderPipeline)return;
            Shader lit=Shader.Find("Universal Render Pipeline/Lit");
            if(!lit)return;
            foreach(var r in GetComponentsInChildren<MeshRenderer>(true)){
                var mats=r.sharedMaterials;
                for(int i=0;i<mats.Length;i++){
                    var m=mats[i];
                    if(!m || m.shader.name!="Standard")continue;
                    if(!copies.TryGetValue(m,out var next)){
                        next=new Material(lit);
                        next.SetColor("_BaseColor",m.color);
                        next.SetTexture("_BaseMap",m.mainTexture);
                        next.SetFloat("_Smoothness",m.GetFloat("_Glossiness"));
                        next.SetFloat("_Metallic",m.GetFloat("_Metallic"));
                        if(m.IsKeywordEnabled("_EMISSION")){
                            next.EnableKeyword("_EMISSION");
                            next.SetColor("_EmissionColor",m.GetColor("_EmissionColor"));
                        }
                        copies.Add(m,next);
                    }
                    mats[i]=next;
                }
                r.sharedMaterials=mats;
            }
        }
        void OnDestroy(){foreach(var m in copies.Values) if(m)Destroy(m);}
    }
}
