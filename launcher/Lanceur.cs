// Kokonoe, le lanceur. Il télécharge le jeu depuis la page GitHub du projet, vérifie chaque morceau, puis le lance.
// Il n'envoie rien, n'installe rien dans Windows, ne demande aucun droit d'administrateur. Compilé avec le compilateur fourni par Windows (csc, .NET 4).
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
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

public class Morceau { public string n { get; set; } public string t { get; set; } public long s { get; set; } public long z { get; set; } public string h { get; set; } }
public class Fichier { public string p { get; set; } public long s { get; set; } public string h { get; set; } public List<Morceau> m { get; set; } }
public class Version_ { public string version { get; set; } public string date { get; set; } public string lanceur { get; set; } public string programme { get; set; } public List<string> notes { get; set; } public List<Fichier> fichiers { get; set; } }
public class Connu { public List<string> m { get; set; } public long s { get; set; } public long d { get; set; } public string h { get; set; } }
public class Etat { public string version { get; set; } public Dictionary<string, Connu> fichiers { get; set; } }

/// Ce qui télécharge et vérifie. Aucun affichage ici.
public class Moteur
{
    public const string LANCEUR = "1.0.0";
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

public class Fenetre : Form
{
    [DllImport("user32.dll")] static extern int SendMessage(IntPtr h, int m, int w, int l); [DllImport("user32.dll")] static extern bool ReleaseCapture();
    static readonly Color PAPIER = Color.FromArgb(250, 242, 226), ROUGE = Color.FromArgb(176, 34, 22), NUIT = Color.FromArgb(12, 14, 20);
    readonly bool en = !System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("fr"); string T(string f, string e) { return en ? e : f; }
    Moteur M; readonly string adresse; string info = "", detail = ""; Rectangle rJouer, rDossier, rReparer, rFermer, rMini; int survol = -1; bool travail; Image fond; FontFamily fam; readonly PrivateFontCollection pol = new PrivateFontCollection(); IntPtr memPol; System.Windows.Forms.Timer horloge = new System.Windows.Forms.Timer { Interval = 200 }; long avF; double debit; DateTime avT = DateTime.Now;

    static string Reglage { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Kokonoe lanceur.txt"); } }
    static string DossierDepart()
    {
        try { if (File.Exists(Reglage)) { string d = File.ReadAllText(Reglage).Trim(); if (d.Length > 3 && Path.IsPathRooted(d)) return d; } } catch { }
        string ici = Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "Kokonoe jeu"); try { Directory.CreateDirectory(ici); string t = Path.Combine(ici, "essai.tmp"); File.WriteAllText(t, ""); File.Delete(t); return ici; } catch { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Kokonoe jeu"); }
    }
    public Fenetre(string a)
    {
        adresse = a; Text = "Kokonoe"; FormBorderStyle = FormBorderStyle.None; ClientSize = new Size(1000, 668); StartPosition = FormStartPosition.CenterScreen; BackColor = NUIT; DoubleBuffered = true; try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
        var A = Assembly.GetExecutingAssembly(); using (var s = A.GetManifestResourceStream("fond.jpg")) if (s != null) using (var i = Image.FromStream(s)) fond = new Bitmap(i, 1000, 563);
        using (var s = A.GetManifestResourceStream("police.ttf")) if (s != null) { var b = new byte[s.Length]; int n = 0, k; while (n < b.Length && (k = s.Read(b, n, b.Length - n)) > 0) n += k; memPol = Marshal.AllocCoTaskMem(b.Length); Marshal.Copy(b, 0, memPol, b.Length); pol.AddMemoryFont(memPol, b.Length); fam = pol.Families[0]; } if (fam == null) fam = FontFamily.GenericSerif;
        rJouer = new Rectangle(736, 588, 236, 58); rDossier = new Rectangle(28, 640, 150, 20); rReparer = new Rectangle(190, 640, 90, 20); rFermer = new Rectangle(958, 10, 30, 30); rMini = new Rectangle(922, 10, 30, 30);
        MouseDown += (o, e) => { if (Zone(e.Location) < 0) { ReleaseCapture(); SendMessage(Handle, 0xA1, 2, 0); } }; MouseMove += (o, e) => { int z = Zone(e.Location); if (z != survol) { survol = z; Cursor = z >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); } }; MouseClick += (o, e) => { if (e.Button == MouseButtons.Left) Clic(Zone(e.Location)); };
        horloge.Tick += (o, e) => { if (travail) { var t = DateTime.Now; double s = (t - avT).TotalSeconds; if (s > 1) { long f = M.Fait; double d = Math.Max(0, (f - avF) / s); debit = debit <= 0 ? d : debit * .7 + d * .3; avF = f; avT = t; } Invalidate(); } }; horloge.Start();
        Shown += (o, e) => { M = new Moteur(adresse, DossierDepart()); Verifier(); }; FormClosing += (o, e) => { if (M != null) M.Arret = true; };
    }
    int Zone(Point p) { if (rFermer.Contains(p)) return 3; if (rMini.Contains(p)) return 4; if (rJouer.Contains(p)) return 0; if (!travail && rDossier.Contains(p)) return 1; if (!travail && M != null && M.Installe && rReparer.Contains(p)) return 2; return -1; }
    void Dire(string i, string d = "") { if (IsDisposed) return; if (InvokeRequired) { try { BeginInvoke((Action)(() => Dire(i, d))); } catch { } return; } info = i; detail = d; Invalidate(); }
    void Fond_(Action a, Action fin) { travail = true; debit = 0; avF = 0; avT = DateTime.Now; Invalidate(); new Thread(() => { Exception x = null; try { a(); } catch (Exception e) { x = e; } if (IsDisposed || M.Arret && x is OperationCanceledException && Disposing) return; try { BeginInvoke((Action)(() => { travail = false; if (x is OperationCanceledException) { M.Arret = false; Dire(T("En pause.", "Paused."), T("Ce qui est déjà pris est gardé.", "What you already have is kept.")); } else if (x != null) Dire(T("Ça n'a pas marché.", "That did not work."), x.Message); else fin(); Invalidate(); })); } catch { } }) { IsBackground = true }.Start(); }
    void Verifier()
    {
        Dire(T("Je regarde s'il y a du nouveau…", "Checking for news…")); M.V = null; Fond_(M.Chercher, () =>
        {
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
            Dire(T("Téléchargement de la version ", "Downloading version ") + M.V.version); Fond_(M.Installer, () => Dire("Version " + M.V.version, T("C'est prêt.", "Ready."))); return;
        }
        if (z == 1) { using (var d = new FolderBrowserDialog { Description = T("Où installer Kokonoe ?", "Where should Kokonoe be installed?"), ShowNewFolderButton = true }) if (d.ShowDialog(this) == DialogResult.OK) { string c = d.SelectedPath; if (!File.Exists(Path.Combine(c, "installe.json")) && Directory.Exists(c) && Directory.EnumerateFileSystemEntries(c).Any()) c = Path.Combine(c, "Kokonoe jeu"); try { File.WriteAllText(Reglage, c); } catch { } M = new Moteur(adresse, c); Verifier(); } }
        if (z == 2) { M.Oublier(); if (M.V == null) Verifier(); else { Dire(T("Je relis tous les fichiers…", "Checking every file…")); Fond_(M.Installer, () => Dire("Version " + M.V.version, T("Tout est en ordre.", "All good."))); } }
    }
    void Jouer()
    {
        try
        {
            if (!Moteur.Redist()) { string r = Path.Combine(M.Dossier, @"Engine\Extras\Redist\en-us\vc_redist.x64.exe"); if (File.Exists(r)) { Dire(T("Un composant de Microsoft manque.", "A Microsoft component is missing."), T("Windows va te demander l'autorisation de l'installer. Ensuite, clique encore sur Jouer.", "Windows will ask to install it. Then click Play again.")); Process.Start(new ProcessStartInfo(r, "/install /passive /norestart") { UseShellExecute = true }); return; } }
            Process.Start(new ProcessStartInfo(M.Programme, "NeufEnceintes") { WorkingDirectory = M.Dossier, UseShellExecute = false }); Dire(T("Bon jeu.", "Enjoy.")); var t = new System.Windows.Forms.Timer { Interval = 4000 }; t.Tick += (o, e) => { t.Stop(); Close(); }; t.Start();
        }
        catch (Exception x) { Dire(T("Le jeu ne démarre pas.", "The game does not start."), x.Message); }
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit; if (fond != null) g.DrawImageUnscaled(fond, 0, 0); using (var b = new LinearGradientBrush(new Rectangle(0, 470, 1000, 96), Color.FromArgb(0, NUIT), NUIT, 90f)) g.FillRectangle(b, 0, 471, 1000, 95); using (var b = new SolidBrush(NUIT)) g.FillRectangle(b, 0, 562, 1000, 106);
        using (var f1 = new Font(fam, 21, GraphicsUnit.Pixel)) using (var f2 = new Font(fam, 15, GraphicsUnit.Pixel)) using (var fb = new Font(fam, 30, GraphicsUnit.Pixel)) using (var p = new SolidBrush(PAPIER)) using (var pf = new SolidBrush(Color.FromArgb(165, PAPIER))) using (var r = new SolidBrush(survol == 0 ? Color.FromArgb(208, 48, 32) : ROUGE)) using (var c = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
        {
            g.DrawString(info, f1, p, 26, 578); string d = detail; if (travail && M != null && M.V != null && M.Total > 0) { double k = Math.Min(1, M.Fait / (double)M.Total); g.FillRectangle(new SolidBrush(Color.FromArgb(50, PAPIER)), 28, 608, 680, 5); g.FillRectangle(r, 28, 608, (float)(680 * k), 5); string reste = debit > 50000 ? T("encore ", "") + Duree((M.Total - M.Fait) / debit) + T("", " left") : ""; d = (k * 100).ToString("0") + " %    " + Go(M.Fait) + " / " + Go(M.Total) + "    " + reste; g.DrawString(d, f2, pf, 26, 616); } else g.DrawString(d, f2, pf, new RectangleF(26, 606, 690, 36));
            string bt = travail ? (M != null && M.V != null ? T("Pause", "Pause") : "…") : M == null ? "…" : M.V == null ? (M.Installe ? T("Jouer", "Play") : T("Réessayer", "Retry")) : M.AJour ? T("Jouer", "Play") : M.Installe ? T("Mettre à jour", "Update") : T("Installer", "Install"); g.FillRectangle(r, rJouer); g.DrawString(bt, fb, p, rJouer, c);
            if (!travail) { g.DrawString(T("Changer de dossier", "Change folder"), f2, survol == 1 ? p : pf, rDossier.X - 2, rDossier.Y); if (M != null && M.Installe) g.DrawString(T("Réparer", "Repair"), f2, survol == 2 ? p : pf, rReparer.X, rReparer.Y); }
            using (var w = new Pen(survol == 3 ? PAPIER : Color.FromArgb(150, PAPIER), 2)) { g.DrawLine(w, 966, 18, 980, 32); g.DrawLine(w, 980, 18, 966, 32); } using (var w = new Pen(survol == 4 ? PAPIER : Color.FromArgb(150, PAPIER), 2)) g.DrawLine(w, 930, 31, 945, 31);
        }
    }
    string Duree(double s) { return s < 90 ? Math.Max(1, (int)s) + " s" : s < 5400 ? (int)(s / 60) + " min" : ((int)(s / 3600)) + " h " + ((int)(s / 60) % 60).ToString("00"); }
    protected override void OnLoad(EventArgs e) { base.OnLoad(e); }
}

public static class Depart
{
    [STAThread] public static int Main(string[] a)
    {
        ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; ServicePointManager.DefaultConnectionLimit = 12; string depot; using (var s = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("depot.txt"))) depot = s.ReadToEnd().Trim();
        // essai sans fenêtre : --essai adresse dossier  (adresse locale seulement)
        if (a.Length == 3 && a[0] == "--essai" && a[1].StartsWith("http://127.0.0.1:")) { try { var m = new Moteur(a[1], a[2]); m.Chercher(); long n = m.APrendre; m.Installer(); File.WriteAllText(Path.Combine(a[2], "essai.txt"), "OK " + m.E.version + " " + n + " " + m.AJour); return 0; } catch (Exception x) { Directory.CreateDirectory(a[2]); File.WriteAllText(Path.Combine(a[2], "essai.txt"), "ECHEC " + x); return 1; } }
        if (a.Length == 2 && a[0] == "--photo") { Application.EnableVisualStyles(); var f = new Fenetre(depot); var t = new System.Windows.Forms.Timer { Interval = 6000 }; f.Opacity = 0; f.ShowInTaskbar = false; t.Tick += (o, e) => { using (var b = new Bitmap(f.Width, f.Height)) { f.DrawToBitmap(b, new Rectangle(0, 0, f.Width, f.Height)); b.Save(a[1]); } f.Close(); }; t.Start(); Application.Run(f); return 0; }
        bool seul; using (new Mutex(true, "KokonoeLanceur", out seul)) { if (!seul) return 0; Application.EnableVisualStyles(); Application.Run(new Fenetre(depot)); } return 0;
    }
}
