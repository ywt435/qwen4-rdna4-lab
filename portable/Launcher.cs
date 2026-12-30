using System;
using System.IO;
using System.IO.Compression;
using System.Drawing;
using System.Windows.Forms;
using System.Diagnostics;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Reflection;
using Microsoft.VisualBasic.Devices;

class Lab : Form {
 const string ID="qwen4-35b-a3b", FileName="qwen4-35b-a3b-iq4r-v4.rad", Api="http://127.0.0.1:18167/v1";
 const string ZipName="Brilliance-2026.12.25-aef0553-win64.zip";
 const string Remote="https://github.com/adamczhang/Brilliance/releases/download/v2026.12.25/"+ZipName;
 const string ZipHash="69ec6a2f244325f536eedc195dac8ee01c79fd5d018ae95275d802972ed340ce";
 const string ModelHash="3e76979973a51a92bbe39a61369cee6d894073d73636d90eeea693e4591f70f5";
 const string EngineHash="c02775756c60431ca63405f7b49ebbbb99a49d94287c5e70dfa6dbe5a14bb1c0";
 const string Engine="bin/radiance-credit.exe";
 static readonly string Root=AppDomain.CurrentDomain.BaseDirectory, Home=Root+"runtime-B", State=Root+"local", Logs=State+"/logs";
 static UTF8Encoding Utf=new UTF8Encoding(false);
 static double Free(){return new ComputerInfo().AvailablePhysicalMemory/1073741824.0;}
 static string Hash(Stream s,Action<int> progress,CancellationToken token){
   byte[] buf=new byte[1024*1024]; int n,last=-1;
   using(var sha=SHA256.Create()){
     while((n=s.Read(buf,0,buf.Length))>0){
       token.ThrowIfCancellationRequested(); sha.TransformBlock(buf,0,n,null,0);
       int p=(int)(100*s.Position/s.Length); if(p!=last){last=p;progress(p);}
     }
     sha.TransformFinalBlock(buf,0,0);
     return BitConverter.ToString(sha.Hash).Replace("-","").ToLowerInvariant();
   }
 }
 static void Require(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
 static Stream Resource(string key){return Assembly.GetExecutingAssembly().GetManifestResourceStream(key);}
 static void ValidateModel(string file,CancellationToken ct,Action<string> say){
   FileInfo f=new FileInfo(file);
   Require(f.Exists && f.Name==FileName && f.Length==42733756416L,"请选择普通版原文件 "+FileName+"，请勿改名。");
   string key=f.FullName+"\n"+f.LastWriteTimeUtc.Ticks+"\n"+ModelHash;
   string stamp=State+"/verified.txt";
   if(!File.Exists(stamp)||File.ReadAllText(stamp)!=key){
     using(var input=File.OpenRead(file))
       Require(Hash(input,p=>say("首次核对模型 SHA-256   ·   "+p+"%"),ct)==ModelHash,"模型校验失败，请核对普通版 IQ4R V4 文件。");
     File.WriteAllText(stamp,key,Utf);
   }
   File.WriteAllText(State+"/model.txt",file,Utf);
 }
 static bool Installed(){return File.Exists(Home+"/ready-"+ZipHash) && File.Exists(Home+"/"+Engine) && File.Exists(Home+"/share/radiance/kernels/libr4d.dll");}
 static void Install(string zip,CancellationToken ct,Action<string> say){
   if(Installed())return;
   Require(!Directory.Exists(Home),"运行库目录不完整，请把启动包解压到新的空目录。");
   string tmp=Root+"setup-"+Guid.NewGuid().ToString("N");
   Directory.CreateDirectory(tmp);
   try{
     if(zip==""){
       ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
       say("连接 GitHub，准备下载运行库…");
       zip=tmp+"/download.tmp";
       var req=(HttpWebRequest)WebRequest.Create(Remote); req.Timeout=30000;req.ReadWriteTimeout=30000;
       req.UserAgent="Qwen4-RDNA4-Lab";
       using(ct.Register(req.Abort))
       using(var response=req.GetResponse())
       using(var src=response.GetResponseStream())
       using(var dest=File.Create(zip)){
         byte[] buffer=new byte[262144]; int n,last=-1;
         while((n=src.Read(buffer,0,buffer.Length))>0){
           dest.Write(buffer,0,n);Require(dest.Length<=546514784,"下载大小异常。");
           int mb=(int)(dest.Length>>20);if(mb!=last){last=mb;say("下载运行库   ·   "+mb+" / 521 MiB");}
         }
       }
     }
     string destRoot=tmp+"/app/";
     using(var fs=File.OpenRead(zip)){
       Require(Hash(fs,p=>say("核对上游运行库   ·   "+p+"%"),ct)==ZipHash,"运行库校验失败，请选择 "+ZipName);
       fs.Position=0;
       using(var z=new ZipArchive(fs,ZipArchiveMode.Read)){
         say("正在解压 AMD 运行库与推理内核…");
         foreach(var e in z.Entries){
           ct.ThrowIfCancellationRequested();
           string k=e.FullName;
           if(k.EndsWith("/")||!(k.StartsWith("bin/")&&k.EndsWith(".dll")||k.StartsWith("share/doc/")||
             k=="share/radiance/architectures/qwen4exp_fp8.dll"||
             Regex.IsMatch(k,@"^share/radiance/kernels/(libr4d|libgeneric|libavx|libref)\.dll$")||
             k.StartsWith("share/radiance/quantizers/")||k.StartsWith("share/radiance-qwen4/")||
             k=="share/radiance/kernels.rkb"||k=="share/radiance/kernels_moe.rkb"))continue;
           string target=Path.GetFullPath(destRoot+k);
           Require(target.StartsWith(Path.GetFullPath(destRoot),StringComparison.OrdinalIgnoreCase),"无效的压缩路径。");
           Directory.CreateDirectory(Path.GetDirectoryName(target));
           e.ExtractToFile(target);
         }
       }
     }
     using(var src=Resource("engine"))using(var dest=File.Create(destRoot+Engine))src.CopyTo(dest);
     File.WriteAllText(destRoot+"ready-"+ZipHash,"B",Utf);
     Directory.Move(destRoot,Home);
   } finally {if(Directory.Exists(tmp))Directory.Delete(tmp,true);}
 }
 static string Config(string model,string run){
   string yaml;
   using(var r=new StreamReader(Resource("profile")))yaml=r.ReadToEnd();
   string key="./models/"+FileName;
   Require(yaml.Contains(key),"模板不匹配。");
   yaml=yaml.Replace(key,"\""+model.Replace('\\','/')+"\"").TrimEnd()+"\n    reasoning-effort: high\n";
   string cfg=run+"/profile.yaml";File.WriteAllText(cfg,yaml,Utf);return cfg;
 }
 static ProcessStartInfo Command(string cfg,string run,bool plan){
   var si=new ProcessStartInfo(Path.Combine(Home,Engine),(plan?"--estimate-gpu-memory 3 ":"")+"--config \""+cfg+"\"");
   si.WorkingDirectory=Home;si.UseShellExecute=false;si.CreateNoWindow=true;
   si.RedirectStandardOutput=si.RedirectStandardError=true;si.StandardOutputEncoding=si.StandardErrorEncoding=Utf;
   var env=si.EnvironmentVariables;
   foreach(string k in Environment.GetEnvironmentVariables().Keys)
     if(Regex.IsMatch(k,@"^(BRILLIANCE_|RADIANCE_|RX_|R4D_)",RegexOptions.IgnoreCase))env.Remove(k);
   env["HIP_VISIBLE_DEVICES"]="0";env["BRILLIANCE_RX_COMPACT"]="1";env["BRILLIANCE_RX_FILE_CACHE"]="0";
   env["BRILLIANCE_SDMA"]="0";env["PAL_DISABLE_SDMA"]="1";env["BRILLIANCE_COPY_KERNELS"]="auto";env["RX_PROMPT_CREDIT"]="64";
   if(plan)env["BRILLIANCE_PLAN_FIGURES"]=run+"/estimate";
   return si;
 }
 static void Review(string run){
   var map=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(File.ReadAllText(run+"/estimate.rank0.json"));
   Require(true.Equals(map["admitted"]),"引擎拒绝内存分配，请检查日志。");
   Require(Convert.ToInt64(map["proc_cap"])-Convert.ToInt64(map["pins"])>=3251L*1048576,"锁页内存余量不足 3251 MiB。");
   string log=File.ReadAllText(run+"/plan.log");
   Require(Regex.IsMatch(log,@"prefill staging\s+[1-9][0-9.]* MiB")&&Regex.IsMatch(log,@"vram split\s+weights .*?experts [0-9.]+ GiB"),"显存预填充或专家分配异常。");
   foreach(string pair in "max-model-len=262144 kv-streaming=49152 kv-host-tokens=262144 num-speculative-tokens=2 max-num-batched-tokens=2048 gpu-memory-mib=15552 host-pool-mib=7680 placement=expert_tiered kv-cache-dtype=i8".Split(' ')){
     Require(Regex.IsMatch(log,"--"+pair.Replace("=","\\s+")+@"\b"),"预检配置不符 "+pair);
   }
 }

 static bool Loaded(string body){
   var data=new JavaScriptSerializer().DeserializeObject(body) as Dictionary<string,object>;
   foreach(Dictionary<string,object> row in (object[])data["data"]){
     if(!ID.Equals(row["id"]))continue;
     if(!row.ContainsKey("status")||row["status"]==null)return true;
     return "loaded".Equals(((Dictionary<string,object>)row["status"])["value"]);
   }
   return false;
 }
 static bool Ready(){
   try{
     var req=(HttpWebRequest)WebRequest.Create(Api+"/models");req.Proxy=null;req.AllowAutoRedirect=false;req.Timeout=req.ReadWriteTimeout=1500;
     using(var resp=req.GetResponse())using(var r=new StreamReader(resp.GetResponseStream())){
       return Loaded(r.ReadToEnd());
     }
   }catch{} return false;
 }
 static void Run(string cfg,string run,bool plan,CancellationToken ct,Action<string> say){
   string log=run+(plan?"/plan.log":"/server.log");
   double startRam=Free();
   if(!plan)Require(startRam>=20.5,"可用内存不足 20.5 GiB，未启动。");
   using(var stream=new StreamWriter(log,false,Utf))
   using(var p=new Process()){
     stream.AutoFlush=true;
     p.StartInfo=Command(cfg,run,plan);
     int started=0,refused=0;
     DataReceivedEventHandler receive=(o,e)=>{
       if(e.Data==null)return;
       if(e.Data.Contains("startup: ready"))Interlocked.Exchange(ref started,1);
       if(e.Data.Contains("[host-floor]"))Interlocked.Exchange(ref refused,1);
       lock(stream)try{stream.WriteLine(e.Data);}catch(IOException){}
     };
     p.OutputDataReceived+=receive;p.ErrorDataReceived+=receive;
     ct.ThrowIfCancellationRequested();
     p.Start();p.BeginOutputReadLine();p.BeginErrorReadLine();
     var clock=Stopwatch.StartNew();bool ready=false;
     try{
       while(!p.WaitForExit(500)){
         ct.ThrowIfCancellationRequested();
         int sec=(int)clock.Elapsed.TotalSeconds;
         if(plan){Require(sec<240,"内存预检超时。");say("预检显存与锁页余量   ·   "+sec+" 秒"); continue;}
         double free=Free();
         Require(free>=2 && startRam-free<=20,"触发系统内存保护，已停止本次服务。");
         if(!ready){
           Require(sec<600,"服务加载超时，请查看日志。");
           ready=Volatile.Read(ref started)==1 && Ready() && !p.HasExited;
           say(ready?"已就绪   ·   可以连接本地模型":"正在加载权重与缓存   ·   "+sec+" 秒");
         }
       }
       p.WaitForExit();ct.ThrowIfCancellationRequested();
       if(plan && p.ExitCode!=0 && Volatile.Read(ref refused)==1)
         throw new Exception("引擎预估剩余内存不足，请关闭占用内存的应用后重试。");
       Require(plan && p.ExitCode==0,(plan?"预检失败":"服务已退出")+"  ("+p.ExitCode+")，请查看日志。");
     }finally{
       if(!p.HasExited){try{p.Kill();}catch(InvalidOperationException){}}
       p.WaitForExit();
     }
   }
 }
 static void StartModel(string model,string zip,bool planOnly,CancellationToken ct,Action<string> say){
   string run=Logs+"/"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,5);
   Directory.CreateDirectory(run);
   try{
     ValidateModel(model,ct,say);Install(zip,ct,say);
     using(var f=File.OpenRead(Home+"/"+Engine))Require(Hash(f,i=>{},ct)==EngineHash,"主程序校验失败。");
     if(!planOnly)Require(Free()>=20.5,"可用内存 "+Free().ToString("F1")+" GiB，需至少 20.5 GiB。请释放内存后重试。");
     using(var sock=new Socket(AddressFamily.InterNetwork,SocketType.Stream,ProtocolType.Tcp)){
       sock.ExclusiveAddressUse=true;
       try{sock.Bind(new IPEndPoint(IPAddress.Loopback,18167));}catch(SocketException){throw new Exception("端口 18167 已占用，请先停止原有服务。");}
     }
     string cfg=Config(model,run);
     say("正在检查显存、锁页余量与 KV 分配…");
     Run(cfg,run,true,ct,say);Review(run);
     if(!planOnly)Run(cfg,run,false,ct,say);
   }catch(Exception e){File.WriteAllText(run+"/launcher.log",e.ToString(),Utf);throw;}
 }
 TextBox path=new TextBox();Label status,mem;Button start,browse,source;
 CancellationTokenSource cancel;
 bool closing;
 string zip="";
 Label Line(string text,int y,int size,int height,Color color){
   var l=new Label{Text=text,Location=new Point(26,y),Size=new Size(592,height),ForeColor=color,
      Font=new Font("Microsoft YaHei UI",size,size>11?FontStyle.Bold:FontStyle.Regular)};
   Controls.Add(l);return l;
 }
 Button Btn(string text,int x,int y,int w,EventHandler fn){
   var b=new Button{Text=text,Location=new Point(x,y),Size=new Size(w,36),FlatStyle=FlatStyle.Flat,BackColor=Color.White};
   b.FlatAppearance.BorderColor=Color.FromArgb(192,205,218);b.Click+=fn;Controls.Add(b);return b;
 }
 void Say(string text){
   if(InvokeRequired){BeginInvoke(new Action<string>(Say),text);return;}
   status.Text=text;status.ForeColor=text.StartsWith("已就绪")?Color.SeaGreen:ForeColor;
 }
 void CopyText(string value){try{Clipboard.SetText(value);}catch{MessageBox.Show(value);}}
 string Pick(string filter){
   using(var f=new OpenFileDialog{Filter=filter,RestoreDirectory=true})return f.ShowDialog()==DialogResult.OK?f.FileName:"";
 }
 async void Toggle(object sender,EventArgs args){
   if(cancel!=null){Say("正在停止…");cancel.Cancel();return;}
   string model=path.Text.Trim().Trim('"');
   if(!File.Exists(model)){browse.PerformClick();model=path.Text;if(!File.Exists(model))return;}
   if(!Installed() && zip=="" && MessageBox.Show("首次需要从 GitHub 下载约 521 MiB 的 Brilliance 运行库。也可取消后选择本地原版 ZIP。继续下载？","准备运行库",MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
   cancel=new CancellationTokenSource();var ct=cancel.Token;
   browse.Enabled=source.Enabled=path.Enabled=false;start.Text="停止";
   try{await Task.Run(()=>StartModel(model,zip,false,ct,Say));}
   catch(Exception ex){Say(ct.IsCancellationRequested?"已停止":ex.Message);if(!ct.IsCancellationRequested)status.ForeColor=Color.Firebrick;}
   finally{
     cancel.Dispose();cancel=null;browse.Enabled=path.Enabled=true;source.Enabled=!Installed();start.Text="启动模型";
     if(closing)Close();
   }
 }
 Lab(){
   Text="Qwen4  ·  RDNA4 Lab     /     B";Font=new Font("Microsoft YaHei UI",10);
   ForeColor=Color.FromArgb(23,47,73);BackColor=Color.FromArgb(245,248,252);
   AutoScaleMode=AutoScaleMode.Dpi;ClientSize=new Size(646,424);FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;StartPosition=FormStartPosition.CenterScreen;
   Line("Qwen4 35B-A3B   /   普通版",22,18,40,ForeColor);
   Line("RX 9060 XT  16 GB     ·     IQ4R V4     ·     256K     ·     高思考     ·     MTP 2",68,10,26,Color.SlateGray);
   Line("模型文件   "+FileName,110,10,25,ForeColor);
   path.SetBounds(28,144,466,30);Controls.Add(path);
   if(File.Exists(State+"/model.txt"))path.Text=File.ReadAllText(State+"/model.txt");
   browse=Btn("选择模型",505,139,111,(o,e)=>{string file=Pick("Radiance 模型|*.rad");if(file!="")path.Text=file;});
   if(File.Exists(Root+ZipName))zip=Root+ZipName;
   status=Line(Installed()?"运行库已就绪，等待启动":"首次启动会校验模型并准备运行库",190,11,48,ForeColor);
   mem=Line("系统可用内存 "+Free().ToString("F1")+" GiB     /     启动前需 20.5 GiB     ·     仅本机访问",238,10,26,Color.SlateGray);
   Line(Api+"     ·     "+ID,273,10,26,ForeColor);
   start=Btn("启动模型",28,310,145,Toggle);start.BackColor=Color.FromArgb(21,94,106);start.ForeColor=Color.White;
   Btn("复制接口地址",182,310,141,(o,e)=>CopyText(Api));Btn("复制模型 ID",332,310,140,(o,e)=>CopyText(ID));
   Btn("查看日志",481,310,135,(o,e)=>Process.Start(Logs));
   source=Btn("选择运行库 ZIP",28,364,176,(o,e)=>{string file=Pick("Brilliance 原版压缩包|*.zip");if(file!=""){zip=file;Say("已选择 "+Path.GetFileName(file));}});
   source.Enabled=!Installed();
   Btn("获取普通版模型",216,364,164,(o,e)=>Process.Start("https://huggingface.co/davetha/Qwen4-35B-A3B-Radiance-IQ4R-V4"));
   Line("关闭窗口会停止本次服务",370,10,24,Color.SlateGray).SetBounds(392,370,230,24);
   var timer=new System.Windows.Forms.Timer{Interval=1000};timer.Tick+=(o,e)=>mem.Text="系统可用内存 "+Free().ToString("F1")+" GiB     /     启动前需 20.5 GiB     ·     仅本机访问";timer.Start();
   FormClosing+=(o,e)=>{if(cancel!=null){e.Cancel=true;closing=true;cancel.Cancel();Say("正在停止服务…");}else timer.Stop();};
 }
 [STAThread] static int Main(string[] args){
   Application.EnableVisualStyles();
   bool first;
   using(var mutex=new Mutex(true,@"Local\Qwen4LabPortableB",out first)){
     if(!first){MessageBox.Show("启动器已打开。");return 1;}
     try{
       Directory.CreateDirectory(Logs);
       if(args.Length==3 && args[0]=="--plan"){
          StartModel(args[1],args[2],true,CancellationToken.None,s=>{});return 0;
       }
       Application.Run(new Lab());return 0;
     }catch(Exception ex){if(args.Length==0)MessageBox.Show(ex.Message,"Qwen4 Lab");return 2;}
   }
 }
}
