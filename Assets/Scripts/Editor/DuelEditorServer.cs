using System;
using System.Diagnostics;
using System.IO;
using System.Net.Sockets;
using System.Text;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
static class DuelEditorServer
{
    const string LocalEndpointKey="WordDuel.EditorEndpoint";
    enum PortStatus { Free, Compatible, InUse }

    static DuelEditorServer(){EditorApplication.playModeStateChanged+=OnPlay;}

    static void OnPlay(PlayModeStateChange change)
    {
        if(change!=PlayModeStateChange.ExitingEditMode || Application.isBatchMode)return;
        SessionState.EraseString(LocalEndpointKey);
        string address=PlayerPrefs.GetString("DuelHost","http://127.0.0.1:8766");
        if(Uri.TryCreate(address,UriKind.Absolute,out var uri) && uri.IsLoopback &&
           uri.Port>=8766 && uri.Port<=8770 && uri.AbsolutePath=="/")StartLocalServer(uri.Port);
    }

    [MenuItem("Tools/Word Duel/Start Local Online Server")]
    static void StartDefaultServer()=>StartLocalServer(8766);

    static void StartLocalServer(int firstPort)
    {
        string script=Path.GetFullPath(Path.Combine(Application.dataPath,"Scripts/Server/duel.py"));
        if(!File.Exists(script))return;
        try{
            for(int port=firstPort;port<=8770;port++){
                PortStatus status=Probe(port);
                if(status==PortStatus.InUse)continue;
                if(status==PortStatus.Free){
                    using(var launched=Process.Start(new ProcessStartInfo{
                        FileName=Application.platform==RuntimePlatform.WindowsEditor?"python":"python3",
                        Arguments="\""+script+"\" --bind 127.0.0.1 --port "+port,
                        UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Path.GetDirectoryName(script)
                    })){}
                }
                SessionState.SetString(LocalEndpointKey,"http://127.0.0.1:"+port);
                return;
            }
            UnityEngine.Debug.LogWarning("Word Duel could not find a free local server port from 8766 to 8770.");
        }catch(Exception ex){
            UnityEngine.Debug.LogWarning("Local duel server: "+ex.Message);
        }
    }

    static PortStatus Probe(int port)
    {
        using(var socket=new TcpClient()){
            try{socket.Connect("127.0.0.1",port);}
            catch(SocketException error){
                return error.SocketErrorCode==SocketError.ConnectionRefused?PortStatus.Free:PortStatus.InUse;
            }
            try{
                using(var stream=socket.GetStream()){
                    stream.ReadTimeout=350;
                    stream.WriteTimeout=350;
                    byte[] request=Encoding.ASCII.GetBytes("GET /health HTTP/1.1\r\nHost: 127.0.0.1\r\nConnection: close\r\n\r\n");
                    stream.Write(request,0,request.Length);
                    using(var reader=new StreamReader(stream)){
                        // The local health response is tiny. Read only as far as the protocol marker.
                        var response=new StringBuilder();
                        while(response.Length<2048){
                            int value=reader.Read();
                            if(value<0)break;
                            response.Append((char)value);
                        }
                        string answer=response.ToString();
                        bool supportsProfile=answer.Contains("\"apiVersion\":2") && answer.Contains("\"learningReport\":true") && answer.Contains("\"phonicsWords\":true");
                        return supportsProfile?PortStatus.Compatible:PortStatus.InUse;
                    }
                }
            }catch(IOException){return PortStatus.InUse;}
        }
    }
}

