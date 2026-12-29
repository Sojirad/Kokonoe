// Kokonoe, le lanceur. Il télécharge le jeu depuis la page GitHub du projet, vérifie chaque morceau, puis le lance.
// Il n'envoie rien, ne demande aucun droit d'administrateur, et ne pose dans Windows qu'un raccourci sur le bureau. Compilé avec le compilateur fourni par Windows (csc, .NET 4).
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

[assembly: AssemblyTitle("Kokonoe")]
[assembly: AssemblyProduct("Kokonoe")]
[assembly: AssemblyDescription("Lanceur du jeu Kokonoe")]
[assembly: AssemblyCompany("Sojirad")]
[assembly: AssemblyCopyright("Sojirad 2026")]
[assembly: AssemblyVersion("1.0.2.0")]
[assembly: AssemblyFileVersion("1.0.2.0")]

public class Morceau { public string n { get; set; } public string t { get; set; } public long s { get; set; } public long z { get; set; } public string h { get; set; } }
public class Fichier { public string p { get; set; } public long s { get; set; } public string h { get; set; } public List<Morceau> m { get; set; } }
public class Version_ { public string version { get; set; } public string date { get; set; } public string lanceur { get; set; } public string programme { get; set; } public List<string> notes { get; set; } public List<Fichier> fichiers { get; set; } }
public class Connu { public List<string> m { get; set; } public long s { get; set; } public long d { get; set; } public string h { get; set; } }
public class Etat { public string version { get; set; } public Dictionary<string, Connu> fichiers { get; set; } }

/// Ce qui télécharge et vérifie. Aucun affichage ici.
public class Moteur
{
    public const string LANCEUR = "1.0.2";
    public readonly string Base, Dossier; public Version_ V; public Etat E = new Etat { fichiers = new Dictionary<string, Connu>() };
    public long Total, Fait; public string Quoi = ""; public volatile bool Arret; readonly object verrou = new object();
    readonly JavaScriptSerializer J = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
    public Moteur(string b, string d) { Base = b.TrimEnd('/'); Dossier = d; Lire(); }
    string FEtat { get { return Path.Combine(Dossier, "installe.json"); } }
    void Lire() { try { if (File.Exists(FEtat)) { var e = J.Deserialize<Etat>(File.ReadAllText(FEtat, Encoding.UTF8)); if (e != null && e.fichiers != null) E = e; } } catch { } }
    void Ecrire() { lock (verrou) { Directory.CreateDirectory(Dossier); string t = FEtat + ".neuf"; File.WriteAllText(t, J.Serialize(E), new UTF8Encoding(false)); if (File.Exists(FEtat)) File.Delete(FEtat); File.Move(t, FEtat); } }

    /// Un chemin venu du réseau ne doit jamais sortir du dossier du jeu.
    string Chemin(string p)
    {
        if (string.IsNullOrEmpty(p) || p.Contains("..") || p.Contains(":") || Path.IsPathRooted(p) || p.IndexOfAny(Path.GetInvalidPathChars()) >= 0) throw new InvalidDataException("Chemin refusé : " + p);
        string r = Path.GetFullPath(Path.Combine(Dossier, p.Replace('/', '\\'))), d = Path.GetFullPath(Dossier).TrimEnd('\\') + "\\"; if (!r.StartsWith(d, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Chemin refusé : " + p); return r;
    }
    static string Hex(byte[] b) { var s = new StringBuilder(64); foreach (byte x in b) s.Append(x.ToString("x2")); return s.ToString(); }
    static string Empreinte(byte[] b, int n) { using (var h = SHA256.Create()) return Hex(h.ComputeHash(b, 0, n)); }

    byte[] Prendre(string url, long max)
    {
        var q = (HttpWebRequest)WebRequest.Create(url); q.UserAgent = "Kokonoe-Lanceur/" + LANCEUR; q.Timeout = 30000; q.ReadWriteTimeout = 30000; q.CachePolicy = new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
        using (var r = q.GetResponse()) using (var f = r.GetResponseStream()) using (var m = new MemoryStream())
        { var t = new byte[131072]; int n; while ((n = f.Read(t, 0, t.Length)) > 0) { if (Arret) throw new OperationCanceledException(); m.Write(t, 0, n); if (m.Length > max) throw new InvalidDataException("Réponse trop longue"); } return m.ToArray(); }
    }
    public void Chercher()
    {
        V = J.Deserialize<Version_>(Encoding.UTF8.GetString(Prendre(Base + "/releases/latest/download/kokonoe.json", 20000000)));
        if (V == null || V.fichiers == null || V.fichiers.Count == 0) throw new InvalidDataException("Liste vide"); foreach (var f in V.fichiers) Chemin(f.p);
    }
    bool EnPlace(Fichier f) { string c = Chemin(f.p); Connu k; if (!File.Exists(c) || !E.fichiers.TryGetValue(f.p, out k)) return false; var i = new FileInfo(c); return i.Length == f.s && k.h == f.h && k.s == i.Length && k.d == i.LastWriteTimeUtc.Ticks; }
    public bool Installe { get { return !string.IsNullOrEmpty(E.version) && File.Exists(Programme); } }
    public string Programme { get { return Path.Combine(Dossier, @"NeufEnceintes\Binaries\Win64\NeufEnceintes.exe"); } }
    public bool AJour { get { return V != null && Installe && V.fichiers.All(EnPlace); } }
    public long APrendre { get { return V == null ? 0 : V.fichiers.Where(f => !EnPlace(f)).Sum(f => Manque(f)); } }
    /// Les morceaux déjà présents, au même endroit, dans la version installée ne se retéléchargent pas.
    long Manque(Fichier f) { Connu k; if (!E.fichiers.TryGetValue(f.p, out k) || k.m == null || !File.Exists(Chemin(f.p))) return f.m.Sum(x => x.z); long n = 0; for (int i = 0; i < f.m.Count; i++) if (i >= k.m.Count || k.m[i] != f.m[i].h) n += f.m[i].z; return n; }
    public void Oublier() { E.fichiers.Clear(); }      // « réparer » : tout est relu

    public void Installer()
    {
        Directory.CreateDirectory(Dossier); var L = V.fichiers.Where(f => !EnPlace(f)).ToList(); Total = L.Sum(f => f.m.Sum(x => x.s)); Fait = 0;
        long besoin = L.Sum(f => f.s) + 200000000, libre = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(Dossier))).AvailableFreeSpace; foreach (var f in L) { string n = Chemin(f.p) + ".neuf"; if (File.Exists(n)) besoin -= new FileInfo(n).Length; }
        if (libre < besoin) throw new IOException("Il manque de la place : il faut environ " + (besoin / 1000000000.0).ToString("0.0") + " Go libres.");
        foreach (var f in L) { Quoi = Path.GetFileName(f.p); UnFichier(f); }
        // ce que l'ancienne version avait posé et que la nouvelle n'a plus : seulement les fichiers que ce lanceur a installés lui-même
        var G = new HashSet<string>(V.fichiers.Select(f => f.p)); foreach (string p in E.fichiers.Keys.ToList()) if (!G.Contains(p)) { try { string c = Chemin(p); if (File.Exists(c)) File.Delete(c); E.fichiers.Remove(p); } catch { } }
        E.version = V.version; Ecrire();
    }
    void UnFichier(Fichier f)
    {
        string c = Chemin(f.p), n = c + ".neuf", j = c + ".fait"; Directory.CreateDirectory(Path.GetDirectoryName(c)); long dep = 0; var pos = new long[f.m.Count]; for (int i = 0; i < f.m.Count; i++) { pos[i] = dep; dep += f.m[i].s; } if (dep != f.s) throw new InvalidDataException("Liste incohérente : " + f.p);
        var ok = new HashSet<string>(); if (File.Exists(n) && File.Exists(j)) foreach (string l in File.ReadAllLines(j)) ok.Add(l);
        using (var w = new FileStream(n, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read)) using (var a = File.Exists(c) ? new FileStream(c, FileMode.Open, FileAccess.Read, FileShare.ReadWrite) : null) using (var g = new StreamWriter(j, true))
        {
            w.SetLength(f.s); object vw = new object(); int suiv = -1; Exception mal = null;
            ThreadStart un = delegate
            {
                while (true)
                {
                    int i = Interlocked.Increment(ref suiv); if (i >= f.m.Count || mal != null || Arret) return; var m = f.m[i]; string cle = i + ":" + m.h;
                    try
                    {
                        byte[] b = null; var t = new byte[m.s]; bool sur = false;
                        if (ok.Contains(cle)) { lock (vw) { w.Position = pos[i]; Tout(w, t); } sur = Empreinte(t, t.Length) == m.h; }      // déjà pris avant une coupure
                        if (!sur)
                        {
                            if (a != null) { lock (vw) { if (a.Length >= pos[i] + m.s) { a.Position = pos[i]; Tout(a, t); b = t; } } if (b != null && Empreinte(b, b.Length) != m.h) b = null; }      // le même morceau existe dans l'ancienne version
                            if (b == null) b = Telecharger(m);
                            lock (vw) { w.Position = pos[i]; w.Write(b, 0, b.Length); w.Flush(); g.WriteLine(cle); g.Flush(); }
                        }
                        Interlocked.Add(ref Fait, m.s);
                    }
                    catch (Exception e) { mal = e; return; }
                }
            };
            var T = Enumerable.Range(0, Math.Min(4, f.m.Count)).Select(x => new Thread(un) { IsBackground = true }).ToList(); foreach (var t in T) t.Start(); foreach (var t in T) t.Join(); if (Arret) throw new OperationCanceledException(); if (mal != null) throw mal;
            w.Position = 0; using (var h = SHA256.Create()) if (Hex(h.ComputeHash(w)) != f.h) { g.Close(); w.Close(); File.Delete(j); throw new InvalidDataException("Fichier abîmé : " + f.p); }
        }
        if (File.Exists(c)) File.Delete(c); File.Move(n, c); File.Delete(j); var o = new FileInfo(c); E.fichiers[f.p] = new Connu { s = o.Length, d = o.LastWriteTimeUtc.Ticks, h = f.h, m = f.m.Select(x => x.h).ToList() }; Ecrire();
    }
    static void Tout(Stream s, byte[] b) { int n = 0, k; while (n < b.Length && (k = s.Read(b, n, b.Length - n)) > 0) n += k; }
    byte[] Telecharger(Morceau m)
    {
        if (m.n.IndexOfAny(new[] { '/', '\\', ':', '?', '#' }) >= 0 || m.t.IndexOfAny(new[] { '/', '\\', ':', '?', '#' }) >= 0) throw new InvalidDataException("Nom refusé"); Exception der = null;
        for (int e = 0; e < 12; e++)
        {
            if (Arret) throw new OperationCanceledException();
            try
            {
                byte[] z = Prendre(Base + "/releases/download/" + m.t + "/" + m.n, m.z + 1024); var b = new byte[m.s]; using (var d = new DeflateStream(new MemoryStream(z), CompressionMode.Decompress)) Tout(d, b); if (Empreinte(b, b.Length) != m.h) throw new InvalidDataException("Morceau abîmé"); return b;
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception x) { der = x; for (int k = 0; k < Math.Min(30, 2 + e * 3) * 4 && !Arret; k++) Thread.Sleep(250); }      // la ligne a coupé : on attend un peu, on reprend au même endroit
        }
        throw new IOException("La connexion ne revient pas. Relance le lanceur plus tard : ce qui est déjà pris est gardé.", der);
    }
    public static bool Redist() { try { using (var k = Microsoft.Win32.RegistryKey.OpenBaseKey(Microsoft.Win32.RegistryHive.LocalMachine, Microsoft.Win32.RegistryView.Registry64).OpenSubKey(@"SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\x64")) return k != null && Convert.ToInt32(k.GetValue("Installed", 0)) == 1; } catch { return true; } }
}

// Le raccourci du bureau, posé par Windows lui-même (IShellLink).
[ComImport, Guid("00021401-0000-0000-C000-000000000046")] class LienWindows { }
[ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")] interface ILien
{
    void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder f, int n, IntPtr d, uint o); void GetIDList(out IntPtr p); void SetIDList(IntPtr p); void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder n, int m); void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string n);
    void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder d, int m); void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string d); void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder a, int m); void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string a); void GetHotkey(out short k); void SetHotkey(short k); void GetShowCmd(out int c); void SetShowCmd(int c);
    void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder i, int m, out int n); void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string i, int n); void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string r, uint z); void Resolve(IntPtr h, uint f); void SetPath([MarshalAs(UnmanagedType.LPWStr)] string f);
}
public static class Raccourci
{
    static string Bureau()
    {
#if ESSAI
        string e = Environment.GetEnvironmentVariable("KOKONOE_BUREAU"); if (!string.IsNullOrEmpty(e)) return e;
#endif
        return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
    }
    /// Une seule fois par installation : si le joueur le supprime, il ne revient pas. S'il est là et que le lanceur a changé de place, il est remis à jour.
    public static bool Poser(string dossier)
    {
        try
        {
            string marque = Path.Combine(dossier, "raccourci.txt"), lien = Path.Combine(Bureau(), "Kokonoe.lnk"), moi = Application.ExecutablePath; bool deja = File.Exists(marque);
            if (deja && (!File.Exists(lien) || File.ReadAllText(marque).Trim() == moi)) return false;
            var l = (ILien)new LienWindows(); l.SetPath(moi); l.SetWorkingDirectory(Path.GetDirectoryName(moi)); l.SetIconLocation(moi, 0); l.SetDescription("Kokonoe : The Seven Moons of Vengeance"); ((System.Runtime.InteropServices.ComTypes.IPersistFile)l).Save(lien, true);
            File.WriteAllText(marque, moi, new UTF8Encoding(false)); return true;
        }
        catch { return false; }
    }
}

public class Fenetre : Form
{
    [DllImport("user32.dll")] static extern int SendMessage(IntPtr h, int m, int w, int l); [DllImport("user32.dll")] static extern bool ReleaseCapture();
    static readonly Color PAPIER = Color.FromArgb(250, 242, 226), ROUGE = Color.FromArgb(176, 34, 22), NUIT = Color.FromArgb(12, 14, 20);
    readonly bool en = !System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("fr"); string T(string f, string e) { return en ? e : f; }
    Moteur M; readonly string adresse; string info = "", detail = ""; Rectangle rJouer, rDossier, rReparer, rFermer, rMini; int survol = -1; bool travail; Bitmap ville, kanji, titre, lueur; readonly Random hasard = new Random(); struct Flocon { public float x, y, z, p, v; } Flocon[] neige = new Flocon[190]; struct Braise { public float x, y, v, p, r; } Braise[] braises = new Braise[26]; readonly Stopwatch montre = Stopwatch.StartNew(); double avImage, lunes, jeuOuvert = -1; float vent, sx, sy; int nouvelle; double tNouvelle; FontFamily fam; readonly PrivateFontCollection pol = new PrivateFontCollection(); IntPtr memPol; System.Windows.Forms.Timer horloge = new System.Windows.Forms.Timer { Interval = 30 }; long avF; double debit; DateTime avT = DateTime.Now;

    static string Reglage { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Kokonoe lanceur.txt"); } }
    static string DossierDepart()
    {
        try { if (File.Exists(Reglage)) { string d = File.ReadAllText(Reglage).Trim(); if (d.Length > 3 && Path.IsPathRooted(d)) return d; } } catch { }
        string ici = Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "Kokonoe jeu"); try { Directory.CreateDirectory(ici); string t = Path.Combine(ici, "essai.tmp"); File.WriteAllText(t, ""); File.Delete(t); return ici; } catch { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Kokonoe jeu"); }
    }
    public Fenetre(string a)
    {
        adresse = a; Text = "Kokonoe"; FormBorderStyle = FormBorderStyle.None; ClientSize = new Size(1000, 668); StartPosition = FormStartPosition.CenterScreen; BackColor = NUIT; DoubleBuffered = true; try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
        var A = Assembly.GetExecutingAssembly(); Func<string, Bitmap> im = n => { using (var s = A.GetManifestResourceStream(n)) using (var i = Image.FromStream(s)) { var b = new Bitmap(i.Width, i.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb); using (var g = Graphics.FromImage(b)) g.DrawImage(i, 0, 0, i.Width, i.Height); return b; } }; ville = im("ville.jpg"); kanji = im("kanji.png"); titre = im("titre.png"); lueur = Halo();
        for (int k = 0; k < neige.Length; k++) neige[k] = new Flocon { x = (float)hasard.NextDouble() * 1000, y = (float)hasard.NextDouble() * 668, z = (float)Math.Pow(hasard.NextDouble(), 1.7), p = (float)hasard.NextDouble() * 6, v = .7f + (float)hasard.NextDouble() * .6f }; for (int k = 0; k < braises.Length; k++) braises[k] = Naitre(true);
        using (var s = A.GetManifestResourceStream("police.ttf")) if (s != null) { var b = new byte[s.Length]; int n = 0, k; while (n < b.Length && (k = s.Read(b, n, b.Length - n)) > 0) n += k; memPol = Marshal.AllocCoTaskMem(b.Length); Marshal.Copy(b, 0, memPol, b.Length); pol.AddMemoryFont(memPol, b.Length); fam = pol.Families[0]; } if (fam == null) fam = FontFamily.GenericSerif;
        rJouer = new Rectangle(736, 588, 236, 58); rDossier = new Rectangle(28, 640, 150, 20); rReparer = new Rectangle(190, 640, 90, 20); rFermer = new Rectangle(958, 10, 30, 30); rMini = new Rectangle(922, 10, 30, 30);
        MouseDown += (o, e) => { if (Zone(e.Location) < 0) { ReleaseCapture(); SendMessage(Handle, 0xA1, 2, 0); } }; MouseMove += (o, e) => { int z = Zone(e.Location); if (z != survol) { survol = z; Cursor = z >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); } }; MouseClick += (o, e) => { if (e.Button == MouseButtons.Left) Clic(Zone(e.Location)); };
        horloge.Tick += (o, e) => { if (WindowState == FormWindowState.Minimized) return; Bouger(); if (travail) { var t = DateTime.Now; double s = (t - avT).TotalSeconds; if (s > 1) { long f = M.Fait; double d = Math.Max(0, (f - avF) / s); debit = debit <= 0 ? d : debit * .7 + d * .3; avF = f; avT = t; } } Invalidate(); }; horloge.Start(); MouseMove += (o, e) => { sx = (e.X - 500) / 500f; sy = (e.Y - 334) / 334f; };
        Shown += (o, e) => { M = new Moteur(adresse, DossierDepart()); Verifier(); }; FormClosing += (o, e) => { if (M != null) M.Arret = true; };
    }
#if ESSAI
    public void Essai() { Clic(0); }
#endif
    int Zone(Point p) { if (rFermer.Contains(p)) return 3; if (rMini.Contains(p)) return 4; if (rJouer.Contains(p)) return 0; if (!travail && rDossier.Contains(p)) return 1; if (!travail && M != null && M.Installe && rReparer.Contains(p)) return 2; return -1; }
    void Dire(string i, string d = "") { if (IsDisposed) return; if (InvokeRequired) { try { BeginInvoke((Action)(() => Dire(i, d))); } catch { } return; } info = i; detail = d; Invalidate(); }
    void Fond_(Action a, Action fin) { travail = true; debit = 0; avF = 0; avT = DateTime.Now; Invalidate(); new Thread(() => { Exception x = null; try { a(); } catch (Exception e) { x = e; } if (IsDisposed || M.Arret && x is OperationCanceledException && Disposing) return; try { BeginInvoke((Action)(() => { travail = false; if (x is OperationCanceledException) { M.Arret = false; Dire(T("En pause.", "Paused."), T("Ce qui est déjà pris est gardé.", "What you already have is kept.")); } else if (x != null) Dire(T("Ça n'a pas marché.", "That did not work."), x.Message); else fin(); Invalidate(); })); } catch { } }) { IsBackground = true }.Start(); }
    void Verifier()
    {
        Dire(T("Je regarde s'il y a du nouveau…", "Checking for news…")); M.V = null; Fond_(M.Chercher, () =>
        {
            if (M.Installe) Raccourci.Poser(M.Dossier);      // les jeux installés avant ce lanceur ont droit au leur
            if (M.AJour) Dire("Version " + M.V.version, T("Tout est à jour.", "Everything is up to date.")); else Dire((M.Installe ? T("Mise à jour : ", "Update: ") : "Version ") + M.V.version, Go(M.APrendre) + T(" à télécharger au plus. Tu peux fermer et reprendre plus tard.", " to download at most. You can close and resume later."));
            if (M.V.lanceur != null && Version.Parse(M.V.lanceur) > Version.Parse(Moteur.LANCEUR)) Dire(info, T("Un nouveau lanceur est disponible sur la page du jeu.", "A new launcher is available on the game page."));
        });
    }
    static string Go(long o) { return o > 900000000 ? (o / 1e9).ToString("0.0") + " Go" : Math.Max(1, o / 1000000) + " Mo"; }
    bool EnJeu() { try { foreach (var p in Process.GetProcessesByName("NeufEnceintes")) { try { if (string.Equals(p.MainModule.FileName, M.Programme, StringComparison.OrdinalIgnoreCase)) return true; } catch { } } } catch { } return false; }
    void Clic(int z)
    {
        if (z == 3) { Close(); return; } if (z == 4) { WindowState = FormWindowState.Minimized; return; } if (M == null) return;
        if (z == 0)
        {
            if (travail) { if (M.V != null) M.Arret = true; return; }
            if (M.V == null && !M.Installe) { Verifier(); return; } if (M.V == null || M.AJour) { Jouer(); return; } if (EnJeu()) { Dire(T("Le jeu est ouvert.", "The game is running."), T("Ferme-le avant de le mettre à jour.", "Close it before updating.")); return; }
            Dire(T("Téléchargement de la version ", "Downloading version ") + M.V.version); Fond_(M.Installer, () => Dire("Version " + M.V.version, Raccourci.Poser(M.Dossier) ? T("C'est prêt. Un raccourci t'attend sur le bureau.", "Ready. A shortcut is waiting on your desktop.") : T("C'est prêt.", "Ready."))); return;
        }
        if (z == 1) { using (var d = new FolderBrowserDialog { Description = T("Où installer Kokonoe ?", "Where should Kokonoe be installed?"), ShowNewFolderButton = true }) if (d.ShowDialog(this) == DialogResult.OK) { string c = d.SelectedPath; if (!File.Exists(Path.Combine(c, "installe.json")) && Directory.Exists(c) && Directory.EnumerateFileSystemEntries(c).Any()) c = Path.Combine(c, "Kokonoe jeu"); try { File.WriteAllText(Reglage, c); } catch { } M = new Moteur(adresse, c); Verifier(); } }
        if (z == 2) { M.Oublier(); if (M.V == null) Verifier(); else { Dire(T("Je relis tous les fichiers…", "Checking every file…")); Fond_(M.Installer, () => Dire("Version " + M.V.version, T("Tout est en ordre.", "All good."))); } }
    }
    void Jouer()
    {
        try
        {
            if (!Moteur.Redist()) { string r = Path.Combine(M.Dossier, @"Engine\Extras\Redist\en-us\vc_redist.x64.exe"); if (File.Exists(r)) { Dire(T("Un composant de Microsoft manque.", "A Microsoft component is missing."), T("Windows va te demander l'autorisation de l'installer. Ensuite, clique encore sur Jouer.", "Windows will ask to install it. Then click Play again.")); Process.Start(new ProcessStartInfo(r, "/install /passive /norestart") { UseShellExecute = true }); return; } }
            Process.Start(new ProcessStartInfo(M.Programme, "NeufEnceintes") { WorkingDirectory = M.Dossier, UseShellExecute = false }); Dire(T("Bon jeu.", "Enjoy.")); var t = new System.Windows.Forms.Timer { Interval = 4000 }; t.Tick += (o, e) => { t.Stop(); Close(); }; t.Start(); jeuOuvert = montre.Elapsed.TotalSeconds;
        }
        catch (Exception x) { Dire(T("Le jeu ne démarre pas.", "The game does not start."), x.Message); }
    }
    // ------------------------------------------------------------ la vie du décor
    static float Doux(double t) { float x = (float)Math.Max(0, Math.Min(1, t)); return x * x * (3 - 2 * x); }
    static Bitmap Halo() { var b = new Bitmap(64, 64, System.Drawing.Imaging.PixelFormat.Format32bppPArgb); using (var g = Graphics.FromImage(b)) using (var c = new GraphicsPath()) { c.AddEllipse(0, 0, 64, 64); using (var p = new PathGradientBrush(c) { CenterColor = Color.FromArgb(150, 255, 96, 40), SurroundColors = new[] { Color.FromArgb(0, 200, 40, 10) } }) g.FillPath(p, c); } return b; }
    Braise Naitre(bool partout) { return new Braise { x = (float)hasard.NextDouble() * 1000, y = partout ? 300 + (float)hasard.NextDouble() * 368 : 680, v = 14 + (float)hasard.NextDouble() * 30, p = (float)hasard.NextDouble() * 6, r = .8f + (float)hasard.NextDouble() * 1.3f }; }
    void Bouger()
    {
        double t = montre.Elapsed.TotalSeconds; float dt = (float)Math.Min(.1, t - avImage); avImage = t; vent = (float)(26 + 34 * Math.Sin(t * .23) + 46 * Math.Max(0, Math.Sin(t * .61 + 1.3) - .55));
        for (int k = 0; k < neige.Length; k++) { var f = neige[k]; f.y += dt * (22 + 95 * f.z) * f.v; f.x += dt * (vent * (.35f + 1.5f * f.z) + 12 * (float)Math.Sin(t * 1.3 + f.p)); if (f.y > 676) { f.y = -8; f.x = (float)hasard.NextDouble() * 1100 - 100; } if (f.x > 1010) f.x -= 1020; if (f.x < -12) f.x += 1020; neige[k] = f; }
        for (int k = 0; k < braises.Length; k++) { var b = braises[k]; b.y -= dt * b.v; b.x += dt * (vent * .4f + 16 * (float)Math.Sin(t * 1.7 + b.p)); if (b.y < 330 || b.x > 1010) b = Naitre(false); braises[k] = b; }
        double but = M == null || M.V == null && !M.Installe ? 0 : travail && M.V != null && M.Total > 0 ? 7.0 * Math.Min(1, M.Fait / (double)M.Total) : M.AJour || M.V == null && M.Installe ? 7 : 0; lunes += (but - lunes) * Math.Min(1, dt * 2.2);
    }
    static void Poser(Graphics g, Image i, float x, float y, float l, float h, float a) { if (a <= .004f) return; using (var at = new System.Drawing.Imaging.ImageAttributes()) { at.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix { Matrix33 = Math.Min(1, a) }); g.DrawImage(i, new[] { new PointF(x, y), new PointF(x + l, y), new PointF(x, y + h) }, new RectangleF(0, 0, i.Width, i.Height), GraphicsUnit.Pixel, at); } }
    /// Une lune : elle se remplit de gauche à droite. La septième est rouge.
    void Lune(Graphics g, float x, float y, float r, float k, bool rouge, double t)
    {
        using (var p = new Pen(Color.FromArgb(95, PAPIER), 1.2f)) g.DrawEllipse(p, x - r, y - r, 2 * r, 2 * r); if (k <= .01f) return; if (rouge) { float b = (float)(.55 + .25 * Math.Sin(t * 1.8)) * k; Poser(g, lueur, x - r * 4, y - r * 4, r * 8, r * 8, b); }
        using (var d = new GraphicsPath()) using (var c = new SolidBrush(rouge ? Color.FromArgb(206, 40, 24) : PAPIER)) { if (k >= .985f) d.AddEllipse(x - r, y - r, 2 * r, 2 * r); else { float w = r * (float)Math.Cos(Math.PI * k); var q = new List<PointF>(); for (int i = 0; i <= 24; i++) { double a = -Math.PI / 2 + Math.PI * i / 24; q.Add(new PointF(x + r * (float)Math.Cos(a), y + r * (float)Math.Sin(a))); } for (int i = 24; i >= 0; i--) { double a = -Math.PI / 2 + Math.PI * i / 24; q.Add(new PointF(x + w * (float)Math.Cos(a), y + r * (float)Math.Sin(a))); } d.AddPolygon(q.ToArray()); } g.FillPath(c, d); }
    }
    void Neige(Graphics g, bool devant, float ouv) { for (int k = 0; k < neige.Length; k++) { var f = neige[k]; if (f.z > .52f != devant) continue; float r = .7f + 2.5f * f.z, x = f.x - sx * 14 * f.z, y = f.y - sy * 8 * f.z; using (var b = new SolidBrush(Color.FromArgb((int)((devant ? 150 : 105) * ouv * (.55 + .45 * f.v / 1.3f)), 226, 232, 244))) g.FillEllipse(b, x - r, y - r, 2 * r, 2 * r); } }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; double t = montre.Elapsed.TotalSeconds; float ouv = Doux(t / 1.6); g.InterpolationMode = InterpolationMode.Bilinear; g.PixelOffsetMode = PixelOffsetMode.HighSpeed; g.CompositingQuality = CompositingQuality.HighSpeed;
        // la ville : elle dérive à peine, et suit un peu la souris
        g.DrawImage(ville, -45 + (float)(20 * Math.Sin(t * .07)) - sx * 9, -16 + (float)(9 * Math.Cos(t * .055)) - sy * 5, 1090, 700); g.SmoothingMode = SmoothingMode.AntiAlias; Neige(g, false, ouv);
        using (var b = new LinearGradientBrush(new Rectangle(0, 400, 1000, 180), Color.FromArgb(0, NUIT), Color.FromArgb(238, NUIT), 90f)) g.FillRectangle(b, 0, 401, 1000, 179); using (var b = new SolidBrush(Color.FromArgb(238, NUIT))) g.FillRectangle(b, 0, 580, 1000, 88);
        foreach (var x in braises) { float a = Doux((x.y - 330) / 120) * ouv * (float)(.6 + .4 * Math.Sin(t * 5 + x.p)); Poser(g, lueur, x.x - 6 * x.r, x.y - 6 * x.r, 12 * x.r, 12 * x.r, a); using (var b = new SolidBrush(Color.FromArgb((int)(220 * Math.Max(0, a)), 255, 178, 92))) g.FillEllipse(b, x.x - x.r, x.y - x.r, 2 * x.r, 2 * x.r); }
        Poser(g, kanji, -sx * 5, -sy * 3, 1000, 668, Doux((t - .5) / 1.3) * (float)(.88 + .10 * Math.Sin(t * .9))); Poser(g, titre, -sx * 2, -sy, 1000, 668, Doux((t - 1.2) / 1.2)); g.PixelOffsetMode = PixelOffsetMode.Default;
        for (int i = 0; i < 7; i++) Lune(g, 305 + (i - 3) * 38 - sx * 2, 286 - sy, 9.5f, Doux(Math.Min(1, Math.Max(0, lunes - i)) * 1.0) * Doux((t - 1.6 - i * .12) / .5), i == 6, t); Neige(g, true, ouv);
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit; bool pret = !travail && M != null && (M.AJour || M.V == null && M.Installe); float bat = (float)(.5 + .5 * Math.Sin(t * 2.1));
        using (var f1 = new Font(fam, 23, GraphicsUnit.Pixel)) using (var f2 = new Font(fam, 15, GraphicsUnit.Pixel)) using (var fb = new Font(fam, 31, GraphicsUnit.Pixel)) using (var p = new SolidBrush(PAPIER)) using (var pf = new SolidBrush(Color.FromArgb(175, PAPIER))) using (var c = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
        {
            // les nouveautés, une phrase à la fois
            if (M != null && M.V != null && M.V.notes != null && M.V.notes.Count > 0) { if (tNouvelle == 0) tNouvelle = t; double q = t - tNouvelle; if (q > 6.5) { nouvelle++; tNouvelle = t; q = 0; } float a = Doux(q / .7) * Doux((6.5 - q) / .7); using (var b = new SolidBrush(Color.FromArgb((int)(210 * a), PAPIER))) using (var v = new SolidBrush(Color.FromArgb((int)(255 * a), 206, 60, 40))) { g.FillPolygon(v, new[] { new PointF(34, 528), new PointF(39, 535), new PointF(34, 542), new PointF(29, 535) }); g.DrawString(M.V.notes[nouvelle % M.V.notes.Count], f2, b, new RectangleF(48, 525, 660, 24)); } }
            g.DrawString(info, f1, p, 24, 572); string d = detail;
            if (travail && M != null && M.V != null && M.Total > 0) { double k = Math.Min(1, M.Fait / (double)M.Total); using (var b = new SolidBrush(Color.FromArgb(45, PAPIER))) g.FillRectangle(b, 28, 606, 680, 3); float l = (float)(680 * k); if (l > 1) { using (var b = new LinearGradientBrush(new RectangleF(27, 605, l + 2, 5), Color.FromArgb(120, 24, 16), Color.FromArgb(232, 74, 40), 0f)) g.FillRectangle(b, 28, 605.5f, l, 4); Poser(g, lueur, 28 + l - 16, 607 - 16, 32, 32, .6f + .4f * bat); } string reste = debit > 50000 ? T("encore ", "") + Duree((M.Total - M.Fait) / debit) + T("", " left") : ""; d = (k * 100).ToString("0") + " %    " + Go(M.Fait) + " / " + Go(M.Total) + "    " + reste; g.DrawString(d, f2, pf, 26, 614); } else g.DrawString(d, f2, pf, new RectangleF(26, 604, 690, 34));
            // le bouton : une laque rouge, qui respire quand le jeu est prêt
            float s = survol == 0 ? 1 : 0; if (pret || s > 0) Poser(g, lueur, rJouer.X - 60, rJouer.Y - 46, rJouer.Width + 120, rJouer.Height + 92, .35f + .35f * bat * (pret ? 1 : 0) + .25f * s); var R = new PointF[] { new PointF(rJouer.X + 9, rJouer.Y), new PointF(rJouer.Right, rJouer.Y), new PointF(rJouer.Right - 9, rJouer.Bottom), new PointF(rJouer.X, rJouer.Bottom) };
            using (var b = new LinearGradientBrush(rJouer, s > 0 ? Color.FromArgb(222, 58, 38) : Color.FromArgb(186, 38, 25), s > 0 ? Color.FromArgb(150, 26, 17) : Color.FromArgb(112, 18, 13), 90f)) g.FillPolygon(b, R); using (var l = new GraphicsPath()) { l.AddPolygon(R); var av = g.Save(); g.SetClip(l); double q = t % 5.5; if (q < 1.1) { float x = rJouer.X - 60 + (float)(q / 1.1) * (rJouer.Width + 120); using (var b = new SolidBrush(Color.FromArgb(38, 255, 236, 210))) g.FillPolygon(b, new[] { new PointF(x, rJouer.Y), new PointF(x + 34, rJouer.Y), new PointF(x + 12, rJouer.Bottom), new PointF(x - 22, rJouer.Bottom) }); } g.Restore(av); } using (var l = new Pen(Color.FromArgb(120, 238, 190, 120), 1)) g.DrawPolygon(l, R);
            string bt = travail ? (M != null && M.V != null ? T("Pause", "Pause") : "…") : M == null ? "…" : M.V == null ? (M.Installe ? T("Jouer", "Play") : T("Réessayer", "Retry")) : M.AJour ? T("Jouer", "Play") : M.Installe ? T("Mettre à jour", "Update") : T("Installer", "Install"); g.DrawString(bt, fb, p, new RectangleF(rJouer.X, rJouer.Y + 1, rJouer.Width, rJouer.Height), c);
            if (!travail) { g.DrawString(T("Changer de dossier", "Change folder"), f2, survol == 1 ? p : pf, rDossier.X - 2, rDossier.Y); if (M != null && M.Installe) g.DrawString(T("Réparer", "Repair"), f2, survol == 2 ? p : pf, rReparer.X, rReparer.Y); }
            using (var w = new Pen(survol == 3 ? PAPIER : Color.FromArgb(150, PAPIER), 2)) { g.DrawLine(w, 966, 18, 980, 32); g.DrawLine(w, 980, 18, 966, 32); } using (var w = new Pen(survol == 4 ? PAPIER : Color.FromArgb(150, PAPIER), 2)) g.DrawLine(w, 930, 31, 945, 31); using (var w = new Pen(Color.FromArgb(60, 238, 190, 120))) g.DrawRectangle(w, 0, 0, 999, 667);
        }
        float noir = Math.Max(1 - ouv, jeuOuvert >= 0 ? Doux((t - jeuOuvert - 1.4) / 2) : 0); if (noir > .003f) using (var b = new SolidBrush(Color.FromArgb((int)(255 * noir), 0, 0, 0))) g.FillRectangle(b, 0, 0, 1000, 668);
    }
    string Duree(double s) { return s < 90 ? Math.Max(1, (int)s) + " s" : s < 5400 ? (int)(s / 60) + " min" : ((int)(s / 3600)) + " h " + ((int)(s / 60) % 60).ToString("00"); }
    protected override void OnLoad(EventArgs e) { base.OnLoad(e); }
}

public static class Depart
{
    [STAThread] public static int Main(string[] a)
    {
        ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; ServicePointManager.DefaultConnectionLimit = 12; string depot; using (var s = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("depot.txt"))) depot = s.ReadToEnd().Trim();
#if ESSAI      // mes essais seulement : rien de tout ça dans le launcher distribué
        // essai sans fenêtre : --essai adresse dossier  (adresse locale seulement)
        if (a.Length == 3 && a[0] == "--essai" && a[1].StartsWith("http://127.0.0.1:")) { try { var m = new Moteur(a[1], a[2]); m.Chercher(); long n = m.APrendre; m.Installer(); File.WriteAllText(Path.Combine(a[2], "essai.txt"), "OK " + m.E.version + " " + n + " " + m.AJour); return 0; } catch (Exception x) { Directory.CreateDirectory(a[2]); File.WriteAllText(Path.Combine(a[2], "essai.txt"), "ECHEC " + x); return 1; } }
        if (a.Length >= 2 && a[0] == "--photo") { Application.EnableVisualStyles(); var f = new Fenetre(depot); var t = new System.Windows.Forms.Timer { Interval = a.Length > 3 ? int.Parse(a[3]) : 7000 }; f.Opacity = 0; f.ShowInTaskbar = false; if (a.Length >= 3 && depot.StartsWith("http://127.0.0.1:")) { var c = new System.Windows.Forms.Timer { Interval = 2500 }; c.Tick += (o, e) => { c.Stop(); f.Essai(); }; c.Start(); } t.Tick += (o, e) => { using (var b = new Bitmap(f.Width, f.Height)) { f.DrawToBitmap(b, new Rectangle(0, 0, f.Width, f.Height)); b.Save(a[1]); } f.Close(); }; t.Start(); Application.Run(f); return 0; }
#endif
        bool seul; using (new Mutex(true, "KokonoeLanceur", out seul)) { if (!seul) return 0; Application.EnableVisualStyles(); Application.Run(new Fenetre(depot)); } return 0;
    }
}
