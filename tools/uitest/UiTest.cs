using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Reflection;
using System.Windows.Forms;
using Achunter.Gui;

internal static class UiTest
{
    [STAThread]
    private static void Main(string[] args)
    {
        string outPath = args.Length > 0 ? args[0] : "shot.png";
        int waitMs = args.Length > 1 ? int.Parse(args[1]) : 8000;
        try { System.Net.ServicePointManager.SecurityProtocol |= System.Net.SecurityProtocolType.Tls12; } catch { }

        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        MainForm form = new MainForm();
        form.TopMost = true;
        form.Show();
        form.Activate();
        form.BringToFront();

        DateTime until = DateTime.UtcNow.AddMilliseconds(waitMs);
        while (DateTime.UtcNow < until)
        {
            Application.DoEvents();
            System.Threading.Thread.Sleep(20);
        }

        ListBox games = (ListBox)Field(form, "_lstGames");
        TextBox search = (TextBox)Field(form, "_txtSearch");
        object allGames = Field(form, "_games");
        object steam = Field(form, "_steam");
        object byId = Field(form, "_byId");
        TextBox log = (TextBox)Field(form, "_txtLog");
        Console.WriteLine("list items: " + games.Items.Count);
        Console.WriteLine("games list: " + (allGames == null ? "null" : allGames.ToString()));
        Console.WriteLine("games count: " + CountOf(allGames));
        Console.WriteLine("byId count: " + CountOf(byId));
        Console.WriteLine("steam connected: " + (steam != null));
        Console.WriteLine("list visible: " + games.Visible + " bounds: " + games.Bounds);
        Console.WriteLine("search text: '" + (search == null ? "?" : search.Text) + "'");
        Console.WriteLine("--- log ---");
        Console.WriteLine(log == null ? "(log yok)" : log.Text);

        Rectangle bounds = form.Bounds;
        using (Bitmap bmp = new Bitmap(bounds.Width, bounds.Height))
        using (Graphics g = Graphics.FromImage(bmp))
        {
            g.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size);
            bmp.Save(outPath, ImageFormat.Png);
        }
        Console.WriteLine("screenshot: " + outPath);

        if (args.Length > 2)
        {
            if (args.Length > 3)
            {
                search.Text = args[3];
                Application.DoEvents();
            }
            int index = int.Parse(args[2]);
            games.SelectedIndex = index;
            DateTime until2 = DateTime.UtcNow.AddMilliseconds(14000);
            while (DateTime.UtcNow < until2)
            {
                Application.DoEvents();
                System.Threading.Thread.Sleep(20);
            }
            DataGridView grid = (DataGridView)Field(form, "_dgvAch");
            Console.WriteLine("grid rows: " + grid.Rows.Count + " cols: " + grid.Columns.Count);
            object achList = Field(form, "_achList");
            Console.WriteLine("achList: " + CountOf(achList));
            if (achList != null)
            {
                int printed = 0;
                foreach (object a in (System.Collections.IEnumerable)achList)
                {
                    Console.WriteLine("  ach: " + a.GetType().GetField("ApiName").GetValue(a) +
                        " hash=" + a.GetType().GetField("IconHash").GetValue(a) +
                        " gray=" + a.GetType().GetField("IconGrayHash").GetValue(a));
                    if (++printed >= 3)
                        break;
                }
            }
            Console.WriteLine("icon cache: " + CountOf(Field(form, "_iconCache")));
            if (grid.Rows.Count > 0)
            {
                for (int c = 0; c < grid.Columns.Count; c++)
                    Console.WriteLine("  col " + c + " (" + grid.Columns[c].Name + ") = " + grid.Rows[0].Cells[c].Value);
            }
            string outPath2 = System.IO.Path.ChangeExtension(outPath, ".game.png");
            Console.WriteLine("form visible: " + form.Visible + " state: " + form.WindowState + " bounds: " + form.Bounds);
            if (args.Length > 4)
            {
                MethodInfo showPage = form.GetType().GetMethod("ShowPage", BindingFlags.NonPublic | BindingFlags.Instance);
                if (showPage != null)
                {
                    showPage.Invoke(form, new object[] { args[4] });
                    Application.DoEvents();
                    System.Threading.Thread.Sleep(600);
                    Application.DoEvents();
                }
            }
            using (Bitmap bmp2 = new Bitmap(bounds.Width, bounds.Height))
            using (Graphics g2 = Graphics.FromImage(bmp2))
            {
                g2.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size);
                bmp2.Save(outPath2, ImageFormat.Png);
            }
            Console.WriteLine("screenshot2: " + outPath2);
        }

        form.Close();
    }

    private static object Field(object target, string name)
    {
        FieldInfo f = target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);
        return f == null ? null : f.GetValue(target);
    }

    private static int CountOf(object collection)
    {
        if (collection == null)
            return -1;
        PropertyInfo count = collection.GetType().GetProperty("Count");
        return count == null ? -1 : (int)count.GetValue(collection, null);
    }
}
