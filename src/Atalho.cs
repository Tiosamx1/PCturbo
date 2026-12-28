using System;
using System.IO;
using System.Reflection;
using System.Threading;
using Microsoft.Win32;

namespace PCTurbo
{
    // Põe o app no Menu Iniciar, para aparecer na pesquisa do Windows.
    static class Atalho
    {
        const string Chave = @"Software\PCTurbo";

        // Só cria uma vez para cada lugar onde o app estiver: quem apagar o atalho não o recebe de volta.
        public static void Garantir()
        {
            var t = new Thread(() =>
            {
                try
                {
                    string exe = Assembly.GetExecutingAssembly().Location;
                    if (exe.StartsWith(Path.GetTempPath(), StringComparison.OrdinalIgnoreCase)) return; // aberto de dentro de um .zip
                    using (var k = Registry.CurrentUser.CreateSubKey(Chave))
                    {
                        if (string.Equals(k.GetValue("Atalho") as string, exe, StringComparison.OrdinalIgnoreCase)) return;
                        Criar(Environment.GetFolderPath(Environment.SpecialFolder.Programs), exe); k.SetValue("Atalho", exe);
                    }
                }
                catch (Exception) { } // sem atalho o app funciona igual
            }) { IsBackground = true };
            t.SetApartmentState(ApartmentState.STA); t.Start();
        }
        public static string Criar(string pasta, string exe)
        {
            string lnk = Path.Combine(pasta, "PC Turbo.lnk"); dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); dynamic a = sh.CreateShortcut(lnk);
            a.TargetPath = exe; a.WorkingDirectory = Path.GetDirectoryName(exe); a.IconLocation = exe + ",0"; a.Description = "PC Turbo"; a.Save(); return lnk;
        }
        public static string Alvo(string lnk) { dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); return sh.CreateShortcut(lnk).TargetPath; }
    }
}
