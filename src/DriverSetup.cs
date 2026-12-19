using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace Ponte
{
    // O instalador é o binário original. O aplicativo não precisa executar elevado.
    internal static class DriverSetup
    {
        const string Expected="89220A7865076B342892F98865F3499FB7C4CFD673159E89D352C360FD014C6A";
        internal const string Caption="Instalar driver e ativar Xbox";
        internal static bool Valid(Stream data)
        {
            using(var sha=SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(data)).Replace("-","")==Expected;
        }

        internal static int WithSetup(Func<string,int> action)
        {
            string folder=Path.Combine(Path.GetTempPath(),"Ponte-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            string path=Path.Combine(folder,"ViGEmBus_1.22.0_x64_x86_arm64.exe");
            try
            {
                using(var data=Program.FileIn("driver.setup"))
                using(var target=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                    data.CopyTo(target);
                // Manter o mesmo arquivo bloqueado para escrita e remoção durante a execução.
                using(var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read))
                {
                    if(!Valid(file))throw new InvalidDataException("O instalador não passou na verificação de integridade.");
                    return action(path);
                }
            }
            finally
            {
                try { File.Delete(path); Directory.Delete(folder,false); }
                catch(IOException) { }
                catch(UnauthorizedAccessException) { }
            }
        }

        internal static int Install()
        {
            if(XboxOutput.DriverPresent)return 0;
            int code=WithSetup(path=>{
                if(XboxOutput.DriverPresent)return 0;
                var launch=new ProcessStartInfo(path,"/qn /norestart") {
                    UseShellExecute=true,Verb="runas",WorkingDirectory=Path.GetDirectoryName(path)
                };
                using(var process=Process.Start(launch))
                {
                    if(process==null)throw new InvalidOperationException("O instalador não foi iniciado pelo Windows.");
                    process.WaitForExit();
                    return process.ExitCode;
                }
            });
            if(code==0||code==3010)
                for(int i=0;i<50&&!XboxOutput.DriverPresent;i++)Thread.Sleep(200);
            return code;
        }

        internal static string Failure(int code)
        {
            switch(code)
            {
                case 1223: case 1602: return "Instalação cancelada. Você ainda pode calibrar o controle.";
                case 3010: case 1641: return "O Windows solicitou uma reinicialização. Salve o trabalho, reinicie o PC e abra o Ponte 360.";
                case 1618: return "Outra instalação está em andamento. Aguarde o término e tente novamente.";
                case 0: return "Instalação concluída, mas o driver ainda não está ativo. Reinicie o PC antes de tentar novamente.";
                default: return "O Windows retornou o código "+code+". Verifique o driver em Aplicativos instalados ou consulte Como usar.";
            }
        }
    }

    internal sealed partial class Shell
    {
        bool installing;
        string setupFeedback="";
        async void XboxAction()
        {
            if(installing||engine==null||engine.Latest.Native)return;
            if(last.Xbox||XboxOutput.DriverPresent)
            {
                engine.WantXbox=!engine.WantXbox;
                return;
            }
            installing=true;
            setupFeedback="";
            UpdateMonitor(last);
            try
            {
                int code=await Task.Run(()=>DriverSetup.Install());
                if(XboxOutput.DriverPresent && (code==0||code==3010))
                {
                    engine.Scan=true;
                    engine.WantXbox=true;
                    Notice("ViGEmBus instalado. Conectando o controle Xbox 360…");
                }
                else setupFeedback=DriverSetup.Failure(code);
            }
            catch(Win32Exception e)
            {
                setupFeedback=e.NativeErrorCode==1223 ? DriverSetup.Failure(1223) : e.Message;
            }
            catch(Exception e) { setupFeedback=e.GetBaseException().Message; }
            finally
            {
                installing=false;
                if(IsLoaded)
                {
                    UpdateMonitor(engine.Latest);
                    if(setupFeedback!="")
                    {
                        Notice(setupFeedback);
                        if(setupFeedback!=DriverSetup.Failure(1223))
                            MessageBox.Show(this,setupFeedback,"Ponte 360 • ViGEmBus",MessageBoxButton.OK,MessageBoxImage.Information);
                    }
                }
            }
        }
    }
}
