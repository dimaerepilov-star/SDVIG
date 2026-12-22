using System;
using System.IO;
using UnityEngine;

namespace Sdvig.Yard
{
    internal static class PlayerProfileProof
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static async void Run()
        {
            var args=Environment.GetCommandLineArgs();
            int proof=Array.IndexOf(args,"-yardProfileProof");
            if(proof<0 || !Application.isBatchMode || Array.IndexOf(args,"-yardOnly")<0)return;
            try
            {
                var walk=UnityEngine.Object.FindFirstObjectByType<YardWalk>();
                var mix=walk.Mix;
                if(mix.ProfilePath==null || !walk.AutomatedInput)throw new InvalidOperationException();
                string action=args[proof+1],transfer=args[proof+2];
                switch(action)
                {
                    case "export":
                        mix.Set(YardMix.Bus.Master,37);
                        mix.Set(YardMix.Bus.Environment,61);
                        mix.Set(YardMix.Bus.Effects,49);
                        mix.Set(YardMix.Bus.Steps,28);
                        mix.SetMotion(18);
                        mix.Save();
                        mix.Export(transfer);
                        break;
                    case "import":
                        if(File.Exists(mix.ProfilePath))throw new InvalidOperationException("Expected clean profile");
                        mix.Import(transfer);
                        mix.Save();
                        break;
                    case "restart":break;
                    case "decline":
                    case "text":
                    case "attach":
                        Debug.LogError("TEST_SECRET_204 C:/Users/TEST_PERSON_204 CODE_204");
                        var archive=PlayerFeedback.Create(mix.Folder);
                        if(action!="decline")await PlayerFeedback.Send(int.Parse(args[proof+3]),"feedback-"+action,
                            action=="attach"?archive:null);
                        break;
                    default:throw new ArgumentException();
                }
                if(mix.ProfileError!=null || mix[YardMix.Bus.Master]!=37 || mix[YardMix.Bus.Environment]!=61 ||
                    mix[YardMix.Bus.Effects]!=49 || mix[YardMix.Bus.Steps]!=28 || mix.CameraMotion!=18 ||
                    mix.Silent || Mathf.Abs(AudioListener.volume-.37f)>.001f)
                    throw new InvalidOperationException("Settings mismatch");
                Debug.Log("[ProfileProof] PASS "+action);
                Application.Quit(0);
            }
            catch(Exception e) { Debug.LogException(e);Application.Quit(1); }
        }
    }
}
