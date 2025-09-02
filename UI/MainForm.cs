using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows.Forms;

namespace TmpConverterUI
{
  public partial class MainForm : Form
  {
    private Ra2Palette currentPalette;
    private string paletteFilePath;
    private UserSettings settings;

    public MainForm()
    {
      InitializeComponent();
    }

    private void InitializeComponent()
    {
      this.SuspendLayout();

      // Form
      this.Text = "TMP to PNG Converter";
      this.Size = new Size(700, 520);
      this.StartPosition = FormStartPosition.CenterScreen;

      // Palette selection
      var lblPalette = new Label()
      {
        Text = "Palette File (.pal):",
        Location = new Point(10, 15),
        Size = new Size(150, 20)
      };

      var txtPalette = new TextBox()
      {
        Location = new Point(10, 35),
        Size = new Size(300, 25),
        ReadOnly = true,
        Name = "txtPalette"
      };

      var btnSelectPalette = new Button()
      {
        Text = "Browse...",
        Location = new Point(320, 35),
        Size = new Size(75, 25)
      };
      btnSelectPalette.Click += BtnSelectPalette_Click;

      // Input folder selection
      var lblInput = new Label()
      {
        Text = "Input Folder:",
        Location = new Point(10, 65),
        Size = new Size(120, 20)
      };

      var txtInput = new TextBox()
      {
        Location = new Point(10, 85),
        Size = new Size(300, 25),
        ReadOnly = true,
        Name = "txtInputFolder"
      };

      var btnBrowseInput = new Button()
      {
        Text = "Browse...",
        Location = new Point(320, 85),
        Size = new Size(75, 25)
      };
      btnBrowseInput.Click += (s, e) =>
      {
        using var fd = new FolderBrowserDialog() { Description = "Select input folder" };
        if (fd.ShowDialog() == DialogResult.OK)
        {
          txtInput.Text = fd.SelectedPath;
          settings.InputFolder = fd.SelectedPath;
          UserSettings.Save(settings);
          UpdateConvertEnabled();
          ScanInputFolder();
        }
      };

      // Output folder selection
      var lblOutput = new Label()
      {
        Text = "Output Folder:",
        Location = new Point(10, 120),
        Size = new Size(120, 20)
      };

      var txtOutput = new TextBox()
      {
        Location = new Point(10, 140),
        Size = new Size(300, 25),
        ReadOnly = true,
        Name = "txtOutputFolder"
      };

      var btnBrowseOutput = new Button()
      {
        Text = "Browse...",
        Location = new Point(320, 140),
        Size = new Size(75, 25)
      };
      btnBrowseOutput.Click += (s, e) =>
      {
        using var fd = new FolderBrowserDialog() { Description = "Select output folder" };
        if (fd.ShowDialog() == DialogResult.OK)
        {
          txtOutput.Text = fd.SelectedPath;
          settings.OutputFolder = fd.SelectedPath;
          UserSettings.Save(settings);
          UpdateConvertEnabled();
        }
      };

      // Tile files selection
      var lblTiles = new Label()
      {
        Text = "Tile Files (.tmp, .tem, .sno, .urb):",
        Location = new Point(10, 180),
        Size = new Size(200, 20)
      };

      var listTiles = new ListBox()
      {
        Location = new Point(10, 200),
        Size = new Size(380, 150),
        Name = "listTiles",
        SelectionMode = SelectionMode.MultiExtended
      };

      // Manual file picking removed per request

      // Convert button
      var btnConvert = new Button()
      {
        Text = "Convert to PNG",
        Location = new Point(10, 360),
        Size = new Size(120, 35),
        BackColor = Color.LightGreen
      };
      btnConvert.Click += BtnConvert_Click;
      btnConvert.Enabled = false; // will enable when folders/palette are valid

      // Progress info
      var lblStatus = new Label()
      {
        Text = "Pick palette, input and output folders to begin",
        Location = new Point(10, 410),
        Size = new Size(400, 20),
        Name = "lblStatus"
      };

      // Add controls
      this.Controls.AddRange(new Control[] {
        lblPalette, txtPalette, btnSelectPalette,
        lblInput, txtInput, btnBrowseInput,
        lblOutput, txtOutput, btnBrowseOutput,
        lblTiles, listTiles,
        btnConvert, lblStatus
      });

      // Load saved settings
      settings = UserSettings.Load();
      if (!string.IsNullOrWhiteSpace(settings.InputFolder))
      {
        txtInput.Text = settings.InputFolder;
        if (Directory.Exists(settings.InputFolder))
        {
          ScanInputFolder();
        }
      }
      if (!string.IsNullOrWhiteSpace(settings.OutputFolder))
      {
        txtOutput.Text = settings.OutputFolder;
      }
      if (!string.IsNullOrWhiteSpace(settings.PalettePath) && File.Exists(settings.PalettePath))
      {
        var txtPaletteBox = this.Controls["txtPalette"] as TextBox;
        txtPaletteBox.Text = Path.GetFileName(settings.PalettePath);
        // load palette
        try
        {
          currentPalette = new Ra2Palette(File.ReadAllBytes(settings.PalettePath));
          paletteFilePath = settings.PalettePath;
        }
        catch { }
      }

      UpdateConvertEnabled();

      this.ResumeLayout(false);
    }

    private void BtnSelectPalette_Click(object sender, EventArgs e)
    {
      using (var dialog = new OpenFileDialog())
      {
        dialog.Filter = "Palette Files (*.pal)|*.pal|All Files (*.*)|*.*";
        dialog.Title = "Select Palette File";

        if (dialog.ShowDialog() == DialogResult.OK)
        {
          try
          {
            byte[] paletteData = File.ReadAllBytes(dialog.FileName);
            if (paletteData.Length != 768)
            {
              MessageBox.Show($"Invalid palette file. Expected 768 bytes, got {paletteData.Length} bytes.",
                            "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
              return;
            }

            currentPalette = new Ra2Palette(paletteData);
            paletteFilePath = dialog.FileName;
            settings.PalettePath = dialog.FileName; UserSettings.Save(settings);

            var txtPalette = this.Controls["txtPalette"] as TextBox;
            txtPalette.Text = Path.GetFileName(dialog.FileName);

            UpdateStatus("Palette loaded successfully");
            UpdateConvertEnabled();
          }
          catch (Exception ex)
          {
            MessageBox.Show($"Error loading palette: {ex.Message}",
                          "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
          }
        }
      }
    }

    private void BtnSelectTiles_Click(object sender, EventArgs e)
    {
      using (var dialog = new OpenFileDialog())
      {
        dialog.Filter = "Tile Files|*.tmp;*.tem;*.sno;*.urb|TMP Files (*.tmp)|*.tmp|TEM Files (*.tem)|*.tem|SNO Files (*.sno)|*.sno|URB Files (*.urb)|*.urb|All Files (*.*)|*.*";
        dialog.Title = "Select Tile Files";
        dialog.Multiselect = true;

        if (dialog.ShowDialog() == DialogResult.OK)
        {
          var listTiles = this.Controls["listTiles"] as ListBox;

          foreach (string fileName in dialog.FileNames)
          {
            if (!listTiles.Items.Contains(fileName))
            {
              listTiles.Items.Add(fileName);
            }
          }

          UpdateStatus($"{listTiles.Items.Count} tile file(s) selected");
        }
      }
    }

    private void BtnConvert_Click(object sender, EventArgs e)
    {
      var listTiles = this.Controls["listTiles"] as ListBox;

      if (currentPalette == null)
      {
        MessageBox.Show("Please select a palette file first.", "No Palette",
                      MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return;
      }

      if (listTiles.Items.Count == 0)
      {
        MessageBox.Show("Please select at least one tile file.", "No Tiles",
                      MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return;
      }

      // Determine output folder: use selected output folder or ask if missing
      string outputFolder = (this.Controls["txtOutputFolder"] as TextBox)?.Text;
      if (string.IsNullOrWhiteSpace(outputFolder))
      {
        using var folderDialog = new FolderBrowserDialog() { Description = "Select output folder for PNG files", ShowNewFolderButton = true };
        if (folderDialog.ShowDialog() != DialogResult.OK) return;
        outputFolder = folderDialog.SelectedPath;
        (this.Controls["txtOutputFolder"] as TextBox).Text = outputFolder;
        settings.OutputFolder = outputFolder; UserSettings.Save(settings);
      }

      // Always scan input folder and convert all matching files
      ScanInputFolder();
      if (listTiles.Items.Count == 0)
      {
        MessageBox.Show("No tiles to convert in input folder.", "No Tiles", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return;
      }
      ConvertFiles(listTiles.Items.Cast<string>().ToArray(), outputFolder);
    }

    private void ConvertFiles(string[] tileFiles, string outputPath)
    {
      var converter = new TmpConverter(currentPalette);
      int converted = 0;
      int failed = 0;

      foreach (string tileFile in tileFiles)
      {
        try
        {
          UpdateStatus($"Converting {Path.GetFileName(tileFile)}...");
          Application.DoEvents();

          byte[] tmpData = File.ReadAllBytes(tileFile);
          using (Bitmap result = converter.ConvertTmpToPng(tmpData))
          {
            Directory.CreateDirectory(outputPath);
            string outputFile = Path.Combine(outputPath,
                Path.GetFileNameWithoutExtension(tileFile) + ".png");

            result.Save(outputFile, ImageFormat.Png);
            converted++;
          }
        }
        catch (Exception ex)
        {
          failed++;
          // Log error but continue with other files
          UpdateStatus($"Failed to convert {Path.GetFileName(tileFile)}: {ex.Message}");
          System.Threading.Thread.Sleep(1000); // Brief pause to show error
        }
      }

      UpdateStatus($"Conversion complete! {converted} files converted, {failed} failed.");

      if (converted > 0)
      {
        try { System.Diagnostics.Process.Start("explorer.exe", outputPath); } catch { }
      }
    }

    private void UpdateStatus(string message)
    {
      var lblStatus = this.Controls["lblStatus"] as Label;
      lblStatus.Text = message;
      lblStatus.Refresh();
    }

    private void UpdateConvertEnabled()
    {
      var btn = this.Controls.OfType<Button>().FirstOrDefault(b => b.Text.StartsWith("Convert"));
      var inBox = this.Controls["txtInputFolder"] as TextBox;
      var outBox = this.Controls["txtOutputFolder"] as TextBox;
      bool ok = inBox != null && Directory.Exists(inBox.Text)
            && outBox != null && (Directory.Exists(outBox.Text) || !string.IsNullOrWhiteSpace(outBox.Text));
      if (btn != null) btn.Enabled = ok;
    }

    private void ScanInputFolder()
    {
      var txtInput = this.Controls["txtInputFolder"] as TextBox;
      var listTiles = this.Controls["listTiles"] as ListBox;
      if (txtInput == null || listTiles == null) return;

      string folder = txtInput.Text;
      if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
      {
        MessageBox.Show("Please select a valid input folder.", "Input Folder", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return;
      }

      string[] exts = new[] { ".tmp", ".tem", ".sno", ".urb", ".new", ".lun", ".des" };
      var files = Directory.EnumerateFiles(folder, "*.*", SearchOption.TopDirectoryOnly)
                           .Where(f => exts.Contains(Path.GetExtension(f).ToLowerInvariant()))
                           .OrderBy(f => f)
                           .ToList();

      listTiles.Items.Clear();
      foreach (var f in files) listTiles.Items.Add(f);

      settings.InputFolder = folder;
      UserSettings.Save(settings);

      UpdateStatus($"Found {files.Count} tile file(s) in input folder");
      UpdateConvertEnabled();
    }
  }
}
