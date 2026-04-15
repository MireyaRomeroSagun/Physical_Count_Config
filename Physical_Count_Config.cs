using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace Persal._003_Physical_Counting_2
{
    public partial class Physical_Count_Config : Form
    {
        #region CAMPOS PRIVADOS

        private string _connectionString;
        private PC_ConfigRepository _repoConfig;

        private int _idSeleccionado = 0;
        private int _usuarioActual;

        private DataGridView _dgvAlmacen;
        private DataGridView _dgvArea;
        private DataGridView _dgvLocacion;
        private HashSet<int> _checkedAreas = new HashSet<int>();
        private HashSet<int> _checkedLocaciones = new HashSet<int>();
        private CheckBox _chkSelectAllLocaciones;
        private bool _cargandoProgramacion = false;

        private const int DEFAULT_WAREHOUSE_ID = 3;
        private readonly int _almacenFijoId = DEFAULT_WAREHOUSE_ID;

        private DataTable _dtPeriodos = null;

        private TextBox _txtNombre;
        private ComboBox _cboPeriodo;
        private ComboBox _cboColor;
        private DateTimePicker _dtpProximo;
        private DataGridView _dgvLista;
        private Panel _pnlAlerta;
        private Label _lblAlerta;

        private Panel _pnlHeader;
        private Button _btnCerrar;
        private Button _btnMaximizar;
        private Button _btnMinimizar;
        private Button _btnCrear;

        private Panel _pnlDerecho;
        private Label _lblTituloDetalle;

        private DataGridView _dgvAlmacenP;
        private DataGridView _dgvAreaP;
        private DataGridView _dgvLocacionP;
        private HashSet<int> _checkedAreasP = new HashSet<int>();

        #endregion

        #region CONSTRUCTORES

        public Physical_Count_Config(string connectionString)
        {
            _connectionString = connectionString ?? "";
            _repoConfig = new PC_ConfigRepository(_connectionString);
            _usuarioActual = ObtenerUsuarioActual();
            SetupUI();
            this.Load += OnFormLoad;
        }

        public Physical_Count_Config() : this("") { }

        public static bool CrearInventarioProgramado(
            int pcConfigId, int usuarioId, out int pcId, out string error)
        {
            var repo = new PC_ConfigRepository(new con().ConnectionString);
            return repo.CrearInventarioAutomatico(pcConfigId, usuarioId, out pcId, out error);
        }

        #endregion

        #region EVENTOS DEL FORM

        private void OnFormLoad(object sender, EventArgs e)
        {
            CargarLista();
            InicializarPeriodos();
            MostrarAlertaSiHayVencidas();

            ConfigurarGridUbicacion(_dgvAlmacenP, true);
            StyleGrid(_dgvAlmacenP);
            ConfigurarGridUbicacion(_dgvAreaP, true);
            StyleGrid(_dgvAreaP);
            ConfigurarGridLocacionPeriodos(_dgvLocacionP);
            StyleGrid(_dgvLocacionP);
        }

        #endregion

        #region SETUP UI

        private void SetupUI()
        {
            this.Text = "Inventory Schedule";
            this.Font = new Font("Segoe UI", 9F);
            this.BackColor = Color.FromArgb(243, 244, 246);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.MinimumSize = new Size(1100, 700);
            this.Size = new Size(1200, 750);
            this.FormBorderStyle = FormBorderStyle.None;
            this.MaximizedBounds = Screen.PrimaryScreen.WorkingArea;

            ApplyRoundedRegion(this, 10);

            var pnlRaiz = new Panel { Dock = DockStyle.Fill, BackColor = this.BackColor };
            this.Controls.Add(pnlRaiz);

            // --- Header ---
            _pnlHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 54,
                BackColor = Color.FromArgb(31, 41, 55),
                Padding = new Padding(16, 0, 8, 0)
            };

            var lblTitulo = new Label
            {
                Text = "Settings to schedule an inventory / Ajustes para programar un inventario",
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 12F, FontStyle.Bold),
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoSize = false
            };

            var pnlChromeRight = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                Width = 140,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                BackColor = Color.FromArgb(31, 41, 55),
                Padding = new Padding(0, 12, 0, 0)
            };

            _btnCerrar = CrearBotonChrome("✕");
            _btnMaximizar = CrearBotonChrome("□");
            _btnMinimizar = CrearBotonChrome("—");

            _btnCerrar.Click += (s, e) => this.Close();
            _btnMaximizar.Click += (s, e) => AlternarMaximizado();
            _btnMinimizar.Click += (s, e) => this.WindowState = FormWindowState.Minimized;

            pnlChromeRight.Controls.Add(_btnCerrar);
            pnlChromeRight.Controls.Add(_btnMaximizar);
            pnlChromeRight.Controls.Add(_btnMinimizar);

            _pnlHeader.MouseDown += Header_MouseDown;
            lblTitulo.MouseDown += Header_MouseDown;

            _pnlHeader.Controls.Add(pnlChromeRight);
            _pnlHeader.Controls.Add(lblTitulo);

            // --- Alerta ---
            _pnlAlerta = new Panel
            {
                Dock = DockStyle.Top,
                Height = 44,
                BackColor = Color.FromArgb(254, 243, 199),
                Padding = new Padding(16, 0, 8, 0),
                Visible = false
            };

            _lblAlerta = new Label
            {
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Segoe UI", 9F),
                ForeColor = Color.FromArgb(120, 53, 15),
                AutoSize = false
            };

            var btnDismiss = new Button
            {
                Text = "Dismiss",
                Dock = DockStyle.Right,
                Width = 80,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(254, 243, 199),
                ForeColor = Color.FromArgb(120, 53, 15),
                Font = new Font("Segoe UI", 8F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnDismiss.FlatAppearance.BorderSize = 0;
            btnDismiss.Click += (s, e) => _pnlAlerta.Visible = false;

            _pnlAlerta.Controls.Add(_lblAlerta);
            _pnlAlerta.Controls.Add(btnDismiss);

            // --- TabControl ---
            var tabControl = new TabControl
            {
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 9.5F),
                Padding = new Point(16, 6)
            };

            // Tab 1: Schedules
            var tabSchedules = new TabPage
            {
                Text = "📅  Schedules",
                BackColor = Color.FromArgb(243, 244, 246),
                Padding = new Padding(10)
            };

            var pnlCuerpo = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(243, 244, 246),
                Padding = new Padding(10)
            };

            var pnlIzquierdo = new Panel
            {
                Dock = DockStyle.Left,
                Width = 340,
                BackColor = Color.White,
                Padding = new Padding(8)
            };

            var btnNueva = new Button
            {
                Text = "+ New Schedule",
                Dock = DockStyle.Top,
                Height = 40,
                Margin = new Padding(0, 0, 0, 8)
            };
            StyleButtonPrimary(btnNueva);
            btnNueva.Click += BtnNueva_Click;

            var pnlSep = new Panel
            {
                Dock = DockStyle.Top,
                Height = 1,
                BackColor = Color.FromArgb(229, 231, 235)
            };

            _dgvLista = new DataGridView
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                MultiSelect = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                ScrollBars = ScrollBars.Both
            };
            StyleGrid(_dgvLista);
            ConfigurarColumnasLista();
            _dgvLista.CellClick += DgvLista_CellClick;
            _dgvLista.CellPainting += DgvLista_CellPainting;

            pnlIzquierdo.Controls.Add(_dgvLista);
            pnlIzquierdo.Controls.Add(pnlSep);
            pnlIzquierdo.Controls.Add(btnNueva);

            var pnlDerecho = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(243, 244, 246),
                Padding = new Padding(10, 0, 0, 0),
                Visible = false
            };
            _pnlDerecho = pnlDerecho;

            var pnlContexto = new Panel
            {
                Dock = DockStyle.Top,
                Height = 38,
                BackColor = Color.FromArgb(239, 246, 255),
                Padding = new Padding(12, 0, 8, 0)
            };

            _lblTituloDetalle = new Label
            {
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(29, 78, 216),
                AutoSize = false
            };

            var lblIcono = new Label
            {
                Text = "",
                Dock = DockStyle.Left,
                Width = 24,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", 11F),
                ForeColor = Color.FromArgb(29, 78, 216)
            };

            var cardDetalle = new ModernCardPanel
            {
                Dock = DockStyle.Top,
                Height = 160,
                Padding = new Padding(16)
            };
            ConstruirPanelDetalle(cardDetalle);

            var cardUbicaciones = new ModernCardPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(16)
            };
            ConstruirArbolUbicaciones(cardUbicaciones);

            var pnlFooter = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 56,
                BackColor = Color.White,
                Padding = new Padding(0, 8, 0, 0)
            };

            pnlContexto.Controls.Add(_lblTituloDetalle);
            pnlContexto.Controls.Add(lblIcono);

            var btnGuardar = new Button { Text = "💾  Save Schedule", Width = 160 };
            StyleButtonPrimary(btnGuardar);
            btnGuardar.Click += BtnGuardar_Click;
            btnGuardar.Dock = DockStyle.Left;

            _btnCrear = new Button { Text = "▶  Create Inventory", Width = 160 };
            StyleButtonPrimary(_btnCrear);
            _btnCrear.BackColor = Color.FromArgb(5, 150, 105);
            _btnCrear.FlatAppearance.MouseOverBackColor = Color.FromArgb(4, 120, 87);
            _btnCrear.FlatAppearance.MouseDownBackColor = Color.FromArgb(3, 90, 60);
            _btnCrear.Enabled = false;
            _btnCrear.Click += BtnCrear_Click;
            _btnCrear.Dock = DockStyle.Left;

            var btnEliminar = new Button { Text = "🗑  Delete", Width = 120 };
            StyleButtonGhost(btnEliminar);
            btnEliminar.Click += BtnEliminar_Click;
            btnEliminar.Dock = DockStyle.Right;

            pnlFooter.Controls.Add(btnEliminar);
            pnlFooter.Controls.Add(_btnCrear);
            pnlFooter.Controls.Add(btnGuardar);

            pnlDerecho.Controls.Add(pnlFooter);
            pnlDerecho.Controls.Add(cardUbicaciones);
            pnlDerecho.Controls.Add(cardDetalle);
            pnlDerecho.Controls.Add(pnlContexto);

            pnlCuerpo.Controls.Add(pnlDerecho);
            pnlCuerpo.Controls.Add(pnlIzquierdo);

            tabSchedules.Controls.Add(pnlCuerpo);
            tabControl.TabPages.Add(tabSchedules);

            // Tab 2: Assign Periods
            var tabPeriodos = new TabPage
            {
                Text = "🏷  Assign Periods",
                BackColor = Color.FromArgb(243, 244, 246),
                Padding = new Padding(10)
            };
            ConstruirTabPeriodos(tabPeriodos);
            tabControl.TabPages.Add(tabPeriodos);

            tabControl.SelectedIndexChanged += (s, e) =>
            {
                if (tabControl.SelectedIndex == 1 && _dgvAlmacenP.DataSource == null)
                {
                    var dt = _repoConfig.CargarAlmacenes();
                    _dgvAlmacenP.DataSource = dt;
                    ActualizarBadge(_dgvAlmacenP, dt.Rows.Count);
                }
            };

            pnlRaiz.Controls.Add(tabControl);
            pnlRaiz.Controls.Add(_pnlAlerta);
            pnlRaiz.Controls.Add(_pnlHeader);

            this.Resize += (s, e) =>
            {
                if (this.WindowState == FormWindowState.Maximized)
                    this.Region = null;
                else
                    ApplyRoundedRegion(this, 10);
            };
        }

        // ─────────────────────────────────────────────────────────────────
        private void ConstruirPanelDetalle(Panel padre)
        {
            var lblTitulo = new Label
            {
                Text = "Schedule Details",
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                ForeColor = Color.FromArgb(31, 41, 55),
                Dock = DockStyle.Top,
                Height = 24,
                AutoSize = false
            };

            var tbl = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 4,
                RowCount = 2,
                BackColor = Color.White,
                Padding = new Padding(0, 8, 0, 0)
            };
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60));
            tbl.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
            tbl.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));

            tbl.Controls.Add(CrearLabel("Name:"), 0, 0);
            _txtNombre = new TextBox { Dock = DockStyle.Fill, Margin = new Padding(0, 4, 8, 4) };
            StyleControl(_txtNombre);
            tbl.Controls.Add(_txtNombre, 1, 0);

            tbl.Controls.Add(CrearLabel("Period:"), 2, 0);
            _cboPeriodo = new ComboBox
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 4, 8, 4),
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            StyleControl(_cboPeriodo);
            _cboPeriodo.SelectedIndexChanged += CboPeriodo_SelectedIndexChanged;
            tbl.Controls.Add(_cboPeriodo, 3, 0);

            tbl.Controls.Add(CrearLabel("Color:"), 0, 1);
            _cboColor = new ComboBox
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 4, 8, 4),
                DropDownStyle = ComboBoxStyle.DropDownList,
                Enabled = false
            };
            StyleControl(_cboColor);
            tbl.Controls.Add(_cboColor, 1, 1);

            tbl.Controls.Add(CrearLabel("Next Inventory:"), 2, 1);
            _dtpProximo = new DateTimePicker
            {
                Format = DateTimePickerFormat.Short,
                Value = DateTime.Today.AddDays(365),
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 4, 8, 4),
                Font = new Font("Segoe UI", 10F)
            };
            _dtpProximo.ValueChanged += (s, e) => ActualizarEstadoBotonCrear();
            tbl.Controls.Add(_dtpProximo, 3, 1);

            padre.Controls.Add(tbl);
            padre.Controls.Add(lblTitulo);
        }

        // ─────────────────────────────────────────────────────────────────
        private void ConstruirArbolUbicaciones(Panel padre)
        {
            var lblTitulo = new Label
            {
                Text = "Locations",
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                ForeColor = Color.FromArgb(31, 41, 55),
                Dock = DockStyle.Top,
                Height = 24,
                AutoSize = false
            };

            var tbl = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 3,
                RowCount = 1,
                BackColor = Color.White,
                Padding = new Padding(0, 8, 0, 0)
            };
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.3F));
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.3F));
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.4F));
            tbl.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            _dgvAlmacen = new DataGridView();
            var colAlmacen = ConstruirColumnaUbicacion("Warehouse", _dgvAlmacen, true, false);
            _dgvAlmacen.CellClick += DgvAlmacen_CellClick;
            tbl.Controls.Add(colAlmacen, 0, 0);

            _dgvArea = new DataGridView();
            var colArea = ConstruirColumnaUbicacion("Area", _dgvArea, true, false);
            _dgvArea.CellContentClick += DgvArea_CellContentClick;
            _dgvArea.CellClick += DgvArea_CellClick;
            tbl.Controls.Add(colArea, 1, 0);

            _dgvLocacion = new DataGridView();
            var colLocacion = ConstruirColumnaUbicacion("Locations", _dgvLocacion, true, true);
            _dgvLocacion.CellContentClick += DgvLocacion_CellContentClick;
            tbl.Controls.Add(colLocacion, 2, 0);

            padre.Controls.Add(tbl);
            padre.Controls.Add(lblTitulo);
        }

        // ─────────────────────────────────────────────────────────────────
        private void ConstruirTabPeriodos(TabPage padre)
        {
            var pnl = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(243, 244, 246),
                Padding = new Padding(10)
            };

            var lblTitulo = new Label
            {
                Text = "Assign a period to each location",
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                ForeColor = Color.FromArgb(31, 41, 55),
                Dock = DockStyle.Top,
                Height = 30,
                AutoSize = false
            };

            var card = new ModernCardPanel { Dock = DockStyle.Fill, Padding = new Padding(16) };

            var lblCard = new Label
            {
                Text = "Locations",
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                ForeColor = Color.FromArgb(31, 41, 55),
                Dock = DockStyle.Top,
                Height = 24,
                AutoSize = false
            };

            var tbl = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 3,
                RowCount = 1,
                BackColor = Color.White,
                Padding = new Padding(0, 8, 0, 0)
            };
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.3F));
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.3F));
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.4F));
            tbl.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            _dgvAlmacenP = new DataGridView();
            var colAlmacen = ConstruirColumnaUbicacion("Warehouse", _dgvAlmacenP, true, false);
            _dgvAlmacenP.CellClick += DgvAlmacenP_CellClick;
            tbl.Controls.Add(colAlmacen, 0, 0);

            _dgvAreaP = new DataGridView();
            var colArea = ConstruirColumnaUbicacion("Area", _dgvAreaP, true, false);
            _dgvAreaP.CellClick += DgvAreaP_CellClick;
            tbl.Controls.Add(colArea, 1, 0);

            _dgvLocacionP = new DataGridView();
            var colLocacion = ConstruirColumnaUbicacion("Locations", _dgvLocacionP, false, false);
            tbl.Controls.Add(colLocacion, 2, 0);


            card.Controls.Add(tbl);
            card.Controls.Add(lblCard);
            pnl.Controls.Add(card);
            pnl.Controls.Add(lblTitulo);
            padre.Controls.Add(pnl);
        }

        // ─────────────────────────────────────────────────────────────────
        private Panel ConstruirColumnaUbicacion(string titulo, DataGridView dgv,
            bool conCheck, bool conSelectAll)
        {
            var pnl = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Padding = new Padding(4)
            };

            var pnlHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 32,
                BackColor = Color.FromArgb(243, 244, 246)
            };

            var lblTitulo = new Label
            {
                Text = titulo,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = Color.FromArgb(31, 41, 55),
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(4, 0, 0, 0)
            };

            var lblBadge = new Label
            {
                Text = "0",
                Dock = DockStyle.Right,
                Width = 40,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", 8F, FontStyle.Bold),
                ForeColor = Color.FromArgb(37, 99, 235),
                BackColor = Color.FromArgb(219, 234, 254)
            };

            // Tag siempre es Label — simple y consistente
            dgv.Tag = lblBadge;

            pnlHeader.Controls.Add(lblTitulo);
            pnlHeader.Controls.Add(lblBadge);

            var txtBuscar = new TextBox
            {
                Dock = DockStyle.Top,
                Height = 28,
                Font = new Font("Segoe UI", 9F),
                ForeColor = Color.FromArgb(156, 163, 175),
                Text = "Search..."
            };
            txtBuscar.GotFocus += (s, e) =>
            {
                if (txtBuscar.Text == "Search...")
                { txtBuscar.Text = ""; txtBuscar.ForeColor = Color.FromArgb(17, 24, 39); }
            };
            txtBuscar.LostFocus += (s, e) =>
            {
                if (txtBuscar.Text == "")
                { txtBuscar.Text = "Search..."; txtBuscar.ForeColor = Color.FromArgb(156, 163, 175); }
            };
            txtBuscar.TextChanged += (s, e) =>
                FiltrarGrid(dgv, txtBuscar.Text == "Search..." ? "" : txtBuscar.Text);

            ConfigurarGridUbicacion(dgv, conCheck);
            dgv.Dock = DockStyle.Fill;
            StyleGrid(dgv);

            if (conSelectAll)
            {
                var pnlSelectAll = new Panel
                {
                    Dock = DockStyle.Top,
                    Height = 30,
                    BackColor = Color.FromArgb(249, 250, 251),
                    Padding = new Padding(6, 0, 0, 0)
                };

                _chkSelectAllLocaciones = new CheckBox
                {
                    Text = "Select All",
                    Font = new Font("Segoe UI", 9F),
                    ForeColor = Color.FromArgb(31, 41, 55),
                    Dock = DockStyle.Fill,
                    TextAlign = ContentAlignment.MiddleLeft,
                    Checked = false
                };
                _chkSelectAllLocaciones.CheckedChanged += ChkSelectAll_CheckedChanged;

                pnlSelectAll.Controls.Add(_chkSelectAllLocaciones);

                // Tag solo guarda el Label del badge
                dgv.Tag = lblBadge;

                pnl.Controls.Add(dgv);
                pnl.Controls.Add(pnlSelectAll);
                pnl.Controls.Add(txtBuscar);
                pnl.Controls.Add(pnlHeader);
            }
            else
            {
                dgv.Tag = lblBadge;
                pnl.Controls.Add(dgv);
                pnl.Controls.Add(txtBuscar);
                pnl.Controls.Add(pnlHeader);
            }

            return pnl;
        }

        // ─────────────────────────────────────────────────────────────────
        private void ConfigurarGridUbicacion(DataGridView dgv, bool conCheck)
        {
            dgv.Columns.Clear();
            dgv.AutoGenerateColumns = false;
            dgv.AllowUserToAddRows = false;
            dgv.AllowUserToDeleteRows = false;
            dgv.MultiSelect = false;
            dgv.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgv.EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2; // ← CAMBIO
            dgv.ReadOnly = false;

            if (conCheck)
                dgv.Columns.Add(new DataGridViewCheckBoxColumn
                {
                    Name = "Selected",
                    HeaderText = "",
                    DataPropertyName = "Selected",
                    Width = 32,
                    ReadOnly = false,
                    ThreeState = false
                });

            dgv.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "Location_ID",
                HeaderText = "ID",
                DataPropertyName = "Location_ID",
                Visible = false,
                ReadOnly = true
            });

            dgv.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "Location_Name",
                HeaderText = "Name",
                DataPropertyName = "Location_Name",
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                ReadOnly = true
            });
        }

        private void ConfigurarGridLocacionPeriodos(DataGridView dgv)
        {
            dgv.Columns.Clear();
            dgv.AutoGenerateColumns = false;
            dgv.AllowUserToAddRows = false;
            dgv.AllowUserToDeleteRows = false;
            dgv.MultiSelect = false;
            dgv.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgv.EditMode = DataGridViewEditMode.EditOnEnter;
            dgv.ReadOnly = false;

            dgv.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "Location_ID",
                HeaderText = "ID",
                DataPropertyName = "Location_ID",
                Visible = false,
                ReadOnly = true
            });

            dgv.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "Location_Name",
                HeaderText = "Location",
                DataPropertyName = "Location_Name",
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                ReadOnly = true
            });

            var cboCol = new DataGridViewComboBoxColumn
            {
                Name = "Period_ID",
                HeaderText = "Period",
                DataPropertyName = "Period_ID",
                Width = 140,
                ReadOnly = false,
                DisplayStyle = DataGridViewComboBoxDisplayStyle.DropDownButton,
                FlatStyle = FlatStyle.Flat
            };
            dgv.Columns.Add(cboCol);

            dgv.CellValueChanged += DgvLocacionP_CellValueChanged;
            dgv.CurrentCellDirtyStateChanged += (s, e) =>
            {
                if (dgv.IsCurrentCellDirty)
                    dgv.CommitEdit(DataGridViewDataErrorContexts.Commit);
            };
        }

        private void ConfigurarColumnasLista()
        {
            _dgvLista.Columns.Clear();
            _dgvLista.Columns.Add(new DataGridViewTextBoxColumn { Name = "Id", HeaderText = "ID", DataPropertyName = "Id", Visible = false });
            _dgvLista.Columns.Add(new DataGridViewTextBoxColumn { Name = "Nombre", HeaderText = "Name", DataPropertyName = "Nombre", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
            _dgvLista.Columns.Add(new DataGridViewTextBoxColumn { Name = "Proximo_Inventario", HeaderText = "Next Date", DataPropertyName = "Proximo_Inventario", Width = 90 });
            _dgvLista.Columns.Add(new DataGridViewTextBoxColumn { Name = "Intervalo_Dias", HeaderText = "Interval", DataPropertyName = "Intervalo_Dias", Width = 60 });
            _dgvLista.Columns.Add(new DataGridViewTextBoxColumn { Name = "Color_Hex", HeaderText = "Color", DataPropertyName = "Color_Hex", Width = 60 });
            _dgvLista.Columns.Add(new DataGridViewTextBoxColumn { Name = "Vencido", HeaderText = "Overdue", DataPropertyName = "Vencido", Visible = false });
            _dgvLista.Columns.Add(new DataGridViewTextBoxColumn { Name = "Ultimo_PC_Id", DataPropertyName = "Ultimo_PC_Id", Visible = false });
        }

        #endregion

        #region CARGA DE DATOS

        private void CargarLista()
        {
            try
            {
                var dt = _repoConfig.CargarProgramaciones(_usuarioActual);
                _dgvLista.DataSource = dt;

                foreach (DataGridViewRow row in _dgvLista.Rows)
                {
                    if (row.DataBoundItem == null) continue;
                    var dr = ((DataRowView)row.DataBoundItem).Row;
                    if (dr["Proximo_Inventario"] != DBNull.Value)
                        row.Cells["Proximo_Inventario"].Value =
                            Convert.ToDateTime(dr["Proximo_Inventario"]).ToString("MM/dd/yyyy");
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error loading schedules: " + ex.Message,
                    "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void InicializarPeriodos()
        {
            try
            {
                if (_dtPeriodos == null || _dtPeriodos.Rows.Count == 0)
                    _dtPeriodos = _repoConfig.CargarPeriodos();

                _cboPeriodo.Items.Clear();
                _cboPeriodo.Items.Add(new ComboItem(0, "— Select Period —"));
                foreach (DataRow p in _dtPeriodos.Rows)
                    _cboPeriodo.Items.Add(new ComboItem(
                        Convert.ToInt32(p["Period_ID"]),
                        p["Period_Name"].ToString()));
                _cboPeriodo.DisplayMember = "Nombre";
                _cboPeriodo.ValueMember = "Id";
                _cboPeriodo.SelectedIndex = 0;

                CargarOpcionesColor(_cboColor);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error loading periods: " + ex.Message,
                    "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void CargarAlmacenes(bool preseleccionar = false)
        {
            try
            {
                var dt = _repoConfig.CargarAlmacenes();

                if (preseleccionar && dt.Rows.Count > 0)
                    dt.Rows[0]["Selected"] = true;

                _dgvAlmacen.DataSource = dt;
                ActualizarBadge(_dgvAlmacen, dt.Rows.Count);

                _dgvArea.DataSource = null; ActualizarBadge(_dgvArea, 0);
                _dgvLocacion.DataSource = null; ActualizarBadge(_dgvLocacion, 0);

                if (preseleccionar)
                    CargarAreas(_almacenFijoId);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error loading warehouses: " + ex.Message,
                    "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void CargarAreas(int almacenId)
        {
            try
            {
                _checkedAreas.Clear();
                var dt = _repoConfig.CargarAreas(almacenId);

                if (_idSeleccionado > 0)
                {
                    var locs = _repoConfig.CargarLocaciones(_idSeleccionado);
                    foreach (DataRow lr in locs.Rows)
                        if (lr["Area_Id"] != DBNull.Value)
                            _checkedAreas.Add(Convert.ToInt32(lr["Area_Id"]));
                }

                foreach (DataRow r in dt.Rows)
                    r["Selected"] = _checkedAreas.Contains(Convert.ToInt32(r["Location_ID"]));

                _dgvArea.DataSource = dt;
                ActualizarBadge(_dgvArea, dt.Rows.Count);

                if (_checkedAreas.Count > 0)
                    CargarLocaciones(new List<int>(_checkedAreas));
                else
                {
                    _dgvLocacion.DataSource = null;
                    ActualizarBadge(_dgvLocacion, 0);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error loading areas: " + ex.Message,
                    "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void CargarLocaciones(List<int> areaIds)
        {
            try
            {
                ResetearCheckSelectAll();

                var itemPeriodo = _cboPeriodo.SelectedItem as ComboItem;
                int periodId = (itemPeriodo != null) ? itemPeriodo.Id : 0;

                if (_dtPeriodos == null || _dtPeriodos.Rows.Count == 0)
                    _dtPeriodos = _repoConfig.CargarPeriodos();

                var dt = _repoConfig.CargarLocacionesPorAreas(areaIds, periodId);

                // Cargar desde BD si hay schedule existente y HashSet vacío (primera carga)
                if (_idSeleccionado > 0 && _checkedLocaciones.Count == 0)
                {
                    var locs = _repoConfig.CargarLocaciones(_idSeleccionado);
                    foreach (DataRow lr in locs.Rows)
                        if (lr["Locacion_Id"] != DBNull.Value)
                            _checkedLocaciones.Add(Convert.ToInt32(lr["Locacion_Id"]));
                }

                // Marcar según HashSet — SIEMPRE, no solo primera vez
                foreach (DataRow r in dt.Rows)
                {
                    int locId = Convert.ToInt32(r["Location_ID"]);
                    r["Selected"] = _checkedLocaciones.Contains(locId); // ← aplica siempre
                }

                _dgvLocacion.DataSource = dt;
                ActualizarBadge(_dgvLocacion, dt.Rows.Count);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error loading locations: " + ex.Message,
                    "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void CargarProgramacionEnFormulario(int id)
        {
            try
            {
                var row = _repoConfig.CargarProgramacion(id);
                if (row == null) return;

                _idSeleccionado = id;
                _txtNombre.Text = Convert.ToString(row["Nombre"]);

                _checkedAreas.Clear();
                _checkedLocaciones.Clear();

                // ✅ Suprimir CboPeriodo_SelectedIndexChanged durante la carga
                _cargandoProgramacion = true;
                SeleccionarPeriodoPorDias(Convert.ToInt32(row["Intervalo_Dias"]));
                _cargandoProgramacion = false;

                _cboColor.Enabled = false;

                if (row["Proximo_Inventario"] != DBNull.Value)
                    _dtpProximo.Value = Convert.ToDateTime(row["Proximo_Inventario"]);

                _dtpProximo.Enabled = (row["Ultimo_PC_Id"] == DBNull.Value);

                // Dispara CargarAreas → CargarLocaciones → llena _checkedLocaciones desde BD
                CargarAlmacenes(preseleccionar: true);

                ActualizarTituloDetalle();
                ActualizarEstadoBotonCrear();
            }
            catch (Exception ex)
            {
                _cargandoProgramacion = false;
                MessageBox.Show("Error loading schedule: " + ex.Message,
                    "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void MostrarAlertaSiHayVencidas()
        {
            try
            {
                var dt = _repoConfig.ObtenerVencidas(_usuarioActual);
                int n = dt.Rows.Count;

                if (n > 0)
                {
                    _lblAlerta.Text = string.Format("⚠  You have {0} scheduled inventory(ies) due. Select one and click Save.", n);
                    _pnlAlerta.Visible = true;
                }
                else
                {
                    _pnlAlerta.Visible = false;
                }

                foreach (DataGridViewRow row in _dgvLista.Rows)
                {
                    if (row.DataBoundItem == null) continue;
                    var dr = ((DataRowView)row.DataBoundItem).Row;
                    bool vencido = dr["Vencido"] != DBNull.Value
                                && Convert.ToInt32(dr["Vencido"]) == 1;
                    if (vencido)
                        row.DefaultCellStyle.BackColor = Color.FromArgb(254, 226, 226);
                }
            }
            catch { }
        }

        private void CargarLocacionesParaPeriodos(List<int> areaIds)
        {
            try
            {
                if (_dtPeriodos == null || _dtPeriodos.Rows.Count == 0)
                    _dtPeriodos = _repoConfig.CargarPeriodos();

                var dt = _repoConfig.CargarLocacionesPorAreas(areaIds, 0);
                var cboCol = _dgvLocacionP.Columns["Period_ID"] as DataGridViewComboBoxColumn;
                if (cboCol != null)
                {
                    cboCol.DataSource = ObtenerPeriodosParaCombo();
                    cboCol.DisplayMember = "Period_Name";
                    cboCol.ValueMember = "Period_ID";
                }

                _dgvLocacionP.DataSource = dt;
                ActualizarBadge(_dgvLocacionP, dt.Rows.Count);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error loading locations: " + ex.Message,
                    "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private DataTable ObtenerPeriodosParaCombo()
        {
            var dt = new DataTable();
            dt.Columns.Add("Period_ID", typeof(int));
            dt.Columns.Add("Period_Name", typeof(string));
            dt.Rows.Add(0, "— None —");

            if (_dtPeriodos != null)
                foreach (DataRow r in _dtPeriodos.Rows)
                    dt.Rows.Add(Convert.ToInt32(r["Period_ID"]), r["Period_Name"].ToString());

            return dt;
        }

        #endregion

        #region EVENTOS DE CONTROLES

        private void BtnNueva_Click(object sender, EventArgs e)
        {
            _idSeleccionado = 0;
            _txtNombre.Text = GenerarNombreAuto();

            if (_cboPeriodo.Items.Count > 0) _cboPeriodo.SelectedIndex = 0;
            _cboColor.SelectedIndex = -1;
            _cboColor.Enabled = false;

            _dtpProximo.Value = DateTime.Today.AddDays(365);
            _dtpProximo.Enabled = true;

            _checkedAreas.Clear();
            _checkedLocaciones.Clear();
            ResetearCheckSelectAll();

            CargarAlmacenes(preseleccionar: false);

            _dgvLista.ClearSelection();
            _pnlDerecho.Visible = true;
            ActualizarTituloDetalle();
            ActualizarEstadoBotonCrear();
        }

        private void BtnCrear_Click(object sender, EventArgs e)
        {
            if (_idSeleccionado <= 0)
            {
                MessageBox.Show("Primero guarde la programación antes de crear el inventario.",
                    "Validación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (_dtpProximo.Value.Date > DateTime.Today)
            {
                MessageBox.Show(string.Format(
                    "El inventario no puede crearse todavía.\n\nFecha programada: {0}\nHoy: {1}",
                    _dtpProximo.Value.Date.ToString("dd/MM/yyyy"),
                    DateTime.Today.ToString("dd/MM/yyyy")),
                    "Fecha no alcanzada", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            try
            {
                var dtConfig = _repoConfig.CargarProgramacion(_idSeleccionado);
                if (dtConfig == null)
                {
                    MessageBox.Show("Configuración no encontrada.", "Error",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                int intervaloDias = Convert.ToInt32(dtConfig["Intervalo_Dias"]);
                DateTime proximoInv = Convert.ToDateTime(dtConfig["Proximo_Inventario"]);

                var dtLoc = _repoConfig.CargarLocaciones(_idSeleccionado);
                if (dtLoc.Rows.Count == 0)
                {
                    MessageBox.Show("La configuración no tiene locaciones asignadas.",
                        "Validación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                var ids = new System.Text.StringBuilder();
                foreach (DataRow r in dtLoc.Rows)
                {
                    if (r["Locacion_Id"] == DBNull.Value) continue;
                    if (ids.Length > 0) ids.Append(",");
                    ids.Append(Convert.ToInt32(r["Locacion_Id"]));
                }

                if (ids.Length == 0)
                {
                    MessageBox.Show("No se encontraron locaciones con ID asignado.",
                        "Validación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                var SF = new Persal.System_Functions();
                var dtMov = new DataTable();
                dtMov = SF.G.SQL_Fill_DataTable(string.Format(
                    "SELECT TOP 1 1 AS Tiene FROM dbo.Movements " +
                    "WHERE Location_ID IN ({0}) AND Quantity > 0.001 AND Active = 1 AND Entry_Type_ID = 1",
                    ids.ToString()), dtMov);

                if (dtMov.Rows.Count == 0)
                {
                    DateTime nuevaFecha = proximoInv.AddDays(intervaloDias);
                    SF.G.ExecuteSQL(string.Format(
                        "UPDATE dbo.PC_Config SET Proximo_Inventario = '{0}' WHERE Id = {1}",
                        nuevaFecha.ToString("yyyy-MM-dd"), _idSeleccionado));

                    _pnlAlerta.Visible = false;
                    MessageBox.Show(string.Format(
                        "📦 No se encontraron movimientos.\n\nPróximo inventario reprogramado al {0}.",
                        nuevaFecha.ToString("dd MMM yyyy",
                            new System.Globalization.CultureInfo("en-US"))),
                        "Sin movimientos — Fecha reprogramada",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);

                    CargarLista();
                    MostrarAlertaSiHayVencidas();
                    ActualizarEstadoBotonCrear();
                    return;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error al verificar movimientos: " + ex.Message,
                    "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            if (MessageBox.Show("¿Desea crear el inventario físico ahora?",
                    "Crear Inventario", MessageBoxButtons.YesNo, MessageBoxIcon.Question)
                != DialogResult.Yes) return;

            int pcId;
            string error;
            bool creado = _repoConfig.CrearInventarioAutomatico(
                _idSeleccionado, _usuarioActual, out pcId, out error);

            if (!creado)
            {
                MessageBox.Show("Error al crear el inventario: " + error,
                    "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            MessageBox.Show("Inventario creado correctamente. Se abrirá el asistente.",
                "Éxito", MessageBoxButtons.OK, MessageBoxIcon.Information);

            try
            {
                var wizard = new PhysicalCountCyclicForm(_connectionString, pcId, 1);
                wizard.ShowDialog();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error al abrir el asistente: " + ex.Message,
                    "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }

            CargarLista();
            MostrarAlertaSiHayVencidas();
            ActualizarEstadoBotonCrear();
        }

        private void DgvLista_CellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;
            var row = _dgvLista.Rows[e.RowIndex];
            if (row.DataBoundItem == null) return;

            int id = Convert.ToInt32(row.Cells["Id"].Value);
            if (id > 0)
            {
                CargarProgramacionEnFormulario(id);
                _pnlDerecho.Visible = true;
                ActualizarTituloDetalle();
            }
        }

        private void DgvLocacion_CellContentClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;
            if (!_dgvLocacion.Columns.Contains("Selected")) return;
            if (e.ColumnIndex != _dgvLocacion.Columns["Selected"].Index) return;

            _dgvLocacion.CommitEdit(DataGridViewDataErrorContexts.Commit);

            var row = _dgvLocacion.Rows[e.RowIndex];
            if (row.DataBoundItem == null) return;

            int id = Convert.ToInt32(row.Cells["Location_ID"].Value);
            if (id <= 0) return;

            // Leer valor YA commiteado por el DGV
            bool siguiente = row.Cells["Selected"].Value != null
                             && row.Cells["Selected"].Value != DBNull.Value
                             && Convert.ToBoolean(row.Cells["Selected"].Value);

            // Sincronizar DataRow
            var drv = (DataRowView)row.DataBoundItem;
            drv.Row["Selected"] = siguiente;

            // Actualizar HashSet
            if (siguiente)
                _checkedLocaciones.Add(id);
            else
                _checkedLocaciones.Remove(id);

            // Desmarcar Select All si se desmarca manualmente
            if (!siguiente && _chkSelectAllLocaciones != null && _chkSelectAllLocaciones.Checked)
            {
                _chkSelectAllLocaciones.CheckedChanged -= ChkSelectAll_CheckedChanged;
                _chkSelectAllLocaciones.Checked = false;
                _chkSelectAllLocaciones.CheckedChanged += ChkSelectAll_CheckedChanged;
            }
        }

        private void DgvLista_CellPainting(object sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            if (_dgvLista.Columns[e.ColumnIndex].Name != "Color_Hex") return;

            e.Handled = true;
            e.PaintBackground(e.ClipBounds, true);

            string hex = Convert.ToString(e.Value);
            if (string.IsNullOrEmpty(hex)) return;

            try
            {
                Color c = ColorDesdeHex(hex);
                var rect = new Rectangle(e.CellBounds.X + 8, e.CellBounds.Y + 8, 16, 16);
                using (var brush = new SolidBrush(c))
                    e.Graphics.FillEllipse(brush, rect);
            }
            catch { }
        }

        private void DgvAlmacen_CellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;
            if (!_dgvAlmacen.Columns.Contains("Selected")) return;
            if (e.ColumnIndex != _dgvAlmacen.Columns["Selected"].Index) return;

            var row = _dgvAlmacen.Rows[e.RowIndex];
            bool actual = row.Cells["Selected"].Value != null
                          && Convert.ToBoolean(row.Cells["Selected"].Value);
            bool siguiente = !actual;
            row.Cells["Selected"].Value = siguiente;

            if (siguiente)
            {
                foreach (DataGridViewRow r in _dgvAlmacen.Rows)
                    if (r.Index != e.RowIndex)
                        r.Cells["Selected"].Value = false;
                CargarAreas(_almacenFijoId);
            }
            else
            {
                _checkedAreas.Clear();
                _checkedLocaciones.Clear();
                ResetearCheckSelectAll();
                _dgvArea.DataSource = null; ActualizarBadge(_dgvArea, 0);
                _dgvLocacion.DataSource = null; ActualizarBadge(_dgvLocacion, 0);
            }
        }

        private void DgvArea_CellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;
            // La columna Selected la maneja CellContentClick
            if (_dgvArea.Columns.Contains("Selected") &&
                e.ColumnIndex == _dgvArea.Columns["Selected"].Index)
                return;
        }

        private void DgvArea_CellContentClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;
            if (!_dgvArea.Columns.Contains("Selected")) return;
            if (e.ColumnIndex != _dgvArea.Columns["Selected"].Index) return;

            _dgvArea.CommitEdit(DataGridViewDataErrorContexts.Commit);

            var row = _dgvArea.Rows[e.RowIndex];
            if (row.DataBoundItem == null) return;

            int id = Convert.ToInt32(row.Cells["Location_ID"].Value);
            if (id <= 0) return;

            bool siguiente = row.Cells["Selected"].Value != null
                          && row.Cells["Selected"].Value != DBNull.Value
                          && Convert.ToBoolean(row.Cells["Selected"].Value);

            var drv = (DataRowView)row.DataBoundItem;
            drv.Row["Selected"] = siguiente;

            if (siguiente)
            {
                _checkedAreas.Add(id);
            }
            else
            {
                _checkedAreas.Remove(id);
                EliminarLocacionesDeArea(id);
                ResetearCheckSelectAll();
            }

            if (_checkedAreas.Count > 0)
                CargarLocaciones(new List<int>(_checkedAreas));
            else
            {
                _dgvLocacion.DataSource = null;
                ActualizarBadge(_dgvLocacion, 0);
                _checkedLocaciones.Clear();
                ResetearCheckSelectAll();
            }
        }

        private void DgvLocacion_CellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;
            if (!_dgvLocacion.Columns.Contains("Selected")) return;
            if (e.ColumnIndex != _dgvLocacion.Columns["Selected"].Index) return;

            var row = _dgvLocacion.Rows[e.RowIndex];
            if (row.DataBoundItem == null) return;

            int id = Convert.ToInt32(row.Cells["Location_ID"].Value);
            if (id <= 0) return;

            // 1) Leer el valor ACTUAL antes del toggle
            bool actual = row.Cells["Selected"].Value != null
                          && row.Cells["Selected"].Value != DBNull.Value
                          && Convert.ToBoolean(row.Cells["Selected"].Value);

            // 2) El toggle lo hacemos NOSOTROS (no el DGV, porque ReadOnly=false pero
            //    CellClick se dispara antes de que el DGV haga commit)
            bool siguiente = !actual;

            // 3) Aplicar al DataRow subyacente Y a la celda
            var drv = (DataRowView)row.DataBoundItem;
            drv.Row["Selected"] = siguiente;
            row.Cells["Selected"].Value = siguiente;

            // 4) Sincronizar HashSet
            if (siguiente)
                _checkedLocaciones.Add(id);
            else
                _checkedLocaciones.Remove(id);

            // 5) Si se desmarca manualmente → desmarcar "Select All" sin disparar evento
            if (!siguiente && _chkSelectAllLocaciones != null
                           && _chkSelectAllLocaciones.Checked)
            {
                _chkSelectAllLocaciones.CheckedChanged -= ChkSelectAll_CheckedChanged;
                _chkSelectAllLocaciones.Checked = false;
                _chkSelectAllLocaciones.CheckedChanged += ChkSelectAll_CheckedChanged;
            }

            _dgvLocacion.InvalidateRow(e.RowIndex);
        }

        private void DgvAlmacenP_CellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;
            if (!_dgvAlmacenP.Columns.Contains("Selected")) return;
            if (e.ColumnIndex != _dgvAlmacenP.Columns["Selected"].Index) return;

            var row = _dgvAlmacenP.Rows[e.RowIndex];
            bool actual = Convert.ToBoolean(row.Cells["Selected"].Value);
            bool siguiente = !actual;
            row.Cells["Selected"].Value = siguiente;

            if (siguiente)
            {
                foreach (DataGridViewRow r in _dgvAlmacenP.Rows)
                    if (r.Index != e.RowIndex)
                        r.Cells["Selected"].Value = false;

                _checkedAreasP.Clear();
                var dt = _repoConfig.CargarAreas(_almacenFijoId);
                foreach (DataRow r in dt.Rows) r["Selected"] = false;

                _dgvAreaP.DataSource = dt;
                ActualizarBadge(_dgvAreaP, dt.Rows.Count);
                _dgvLocacionP.DataSource = null;
                ActualizarBadge(_dgvLocacionP, 0);
            }
            else
            {
                _checkedAreasP.Clear();
                _dgvAreaP.DataSource = null; ActualizarBadge(_dgvAreaP, 0);
                _dgvLocacionP.DataSource = null; ActualizarBadge(_dgvLocacionP, 0);
            }
        }

        private void DgvAreaP_CellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;
            if (!_dgvAreaP.Columns.Contains("Selected")) return;
            if (e.ColumnIndex != _dgvAreaP.Columns["Selected"].Index) return;

            var row = _dgvAreaP.Rows[e.RowIndex];
            int id = Convert.ToInt32(row.Cells["Location_ID"].Value);
            if (id <= 0) return;

            bool actual = Convert.ToBoolean(row.Cells["Selected"].Value);
            bool siguiente = !actual;
            row.Cells["Selected"].Value = siguiente;

            if (siguiente) _checkedAreasP.Add(id);
            else _checkedAreasP.Remove(id);

            if (_checkedAreasP.Count > 0)
                CargarLocacionesParaPeriodos(new List<int>(_checkedAreasP));
            else
            {
                _dgvLocacionP.DataSource = null;
                ActualizarBadge(_dgvLocacionP, 0);
            }
        }

        private void DgvLocacionP_CellValueChanged(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;
            if (!_dgvLocacionP.Columns.Contains("Period_ID")) return;
            if (e.ColumnIndex != _dgvLocacionP.Columns["Period_ID"].Index) return;

            var cell = _dgvLocacionP.Rows[e.RowIndex].Cells["Period_ID"] as DataGridViewComboBoxCell;
            if (cell == null) return;

            var idCell = _dgvLocacionP.Rows[e.RowIndex].Cells["Location_ID"];
            if (idCell.Value == null) return;
            int locationId = Convert.ToInt32(idCell.Value);
            if (locationId <= 0) return;

            int? periodId = null;
            if (cell.Value != null && cell.Value != DBNull.Value)
            {
                int val = Convert.ToInt32(cell.Value);
                if (val > 0) periodId = val;
            }

            string error;
            bool ok = _repoConfig.GuardarPeriodoLocacion(locationId, periodId, out error);
            if (!ok)
                MessageBox.Show("Error saving period: " + error,
                    "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        private void CboPeriodo_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_cargandoProgramacion) return; // ✅ guard

            var item = _cboPeriodo.SelectedItem as ComboItem;
            if (item == null || item.Id == 0) { _cboColor.Enabled = false; return; }

            var colorItem = ObtenerColorItemDePeriodo(item.Id);
            SeleccionarColorEnCombo(colorItem.Hex);
            _cboColor.Enabled = false;

            _checkedLocaciones.Clear();
            _checkedAreas.Clear();
            ResetearCheckSelectAll();

            if (_idSeleccionado > 0)
            {
                string error;
                bool ok = _repoConfig.EliminarTodasLasLocaciones(_idSeleccionado, out error);
                if (!ok)
                    MessageBox.Show("Error al limpiar locaciones: " + error,
                        "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }

            _dgvLocacion.DataSource = null;
            ActualizarBadge(_dgvLocacion, 0);

            if (_dgvArea.DataSource is DataTable dtArea)
                foreach (DataRow r in dtArea.Rows)
                    r["Selected"] = false;

            if (_checkedAreas.Count > 0)
                CargarLocaciones(new List<int>(_checkedAreas));
        }


        private void ChkSelectAll_CheckedChanged(object sender, EventArgs e)
        {
            SeleccionarTodasLocaciones(_dgvLocacion, _chkSelectAllLocaciones.Checked);
        }

        private void BtnGuardar_Click(object sender, EventArgs e) { GuardarProgramacion(); }

        private void BtnEliminar_Click(object sender, EventArgs e)
        {
            if (_idSeleccionado <= 0)
            {
                MessageBox.Show("Please select a schedule to delete.",
                    "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (MessageBox.Show("Are you sure you want to delete this schedule?",
                    "Confirm Delete", MessageBoxButtons.YesNo, MessageBoxIcon.Warning)
                != DialogResult.Yes) return;

            string error;
            bool ok = _repoConfig.Eliminar(_idSeleccionado, out error);

            if (!ok)
            {
                MessageBox.Show("Error deleting schedule: " + error,
                    "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            MessageBox.Show("Schedule deleted successfully.",
                "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);

            _idSeleccionado = 0;
            CargarLista();
            LimpiarFormulario();
            _pnlDerecho.Visible = false;
        }

        private void ActualizarEstadoBotonCrear()
        {
            if (_btnCrear == null) return;

            bool haySchedule = _idSeleccionado > 0;
            bool fechaVencida = _dtpProximo.Value.Date <= DateTime.Today;
            _btnCrear.Enabled = haySchedule && fechaVencida;

            if (_btnCrear.Enabled)
            { _btnCrear.BackColor = Color.FromArgb(5, 150, 105); _btnCrear.ForeColor = Color.White; }
            else
            { _btnCrear.BackColor = Color.FromArgb(209, 213, 219); _btnCrear.ForeColor = Color.FromArgb(107, 114, 128); }
        }

        #endregion

        #region LÓGICA DE NEGOCIO

        private void GuardarProgramacion()
        {
            string nombre = (_txtNombre.Text ?? "").Trim();
            if (nombre.Length == 0)
            {
                MessageBox.Show("Por favor ingrese un nombre.", "Validación",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _txtNombre.Focus(); return;
            }

            var itemPeriodo = _cboPeriodo.SelectedItem as ComboItem;
            if (itemPeriodo == null || itemPeriodo.Id == 0)
            {
                MessageBox.Show("Por favor seleccione un periodo.", "Validación",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _cboPeriodo.Focus(); return;
            }

            int periodId = itemPeriodo.Id;
            int intervalo = ObtenerDiasDePeriodo(periodId);
            if (intervalo <= 0)
            {
                MessageBox.Show("El periodo seleccionado no tiene días configurados.",
                    "Validación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var locaciones = ObtenerLocacionesSeleccionadas();
            if (locaciones.Count == 0)
            {
                MessageBox.Show("Seleccione al menos una locación.", "Validación",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var dto = new PC_ConfigDto
            {
                Id = _idSeleccionado,
                Nombre = nombre,
                IntervaloDias = intervalo,
                ColorHex = ObtenerColorSeleccionado(),
                FechaBase = DateTime.Today,
                ProximoInventario = _dtpProximo.Value.Date,
                CreadoPor = _usuarioActual,
                Locaciones = locaciones
            };

            int nuevoId;
            string error;
            bool ok = _repoConfig.Guardar(dto, out nuevoId, out error);

            if (!ok)
            {
                MessageBox.Show("Error al guardar: " + error,
                    "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            if (_idSeleccionado == 0) _idSeleccionado = nuevoId;

            MessageBox.Show("Programación guardada correctamente.",
                "Éxito", MessageBoxButtons.OK, MessageBoxIcon.Information);

            CargarLista();
            MostrarAlertaSiHayVencidas();
            ActualizarEstadoBotonCrear();
        }

        private void LimpiarFormulario()
        {
            _txtNombre.Text = "";
            if (_cboPeriodo.Items.Count > 0) _cboPeriodo.SelectedIndex = 0;
            if (_cboColor.Items.Count > 0) _cboColor.SelectedIndex = 0;
            _dtpProximo.Value = DateTime.Today.AddDays(365);
            _dtpProximo.Enabled = true;
            _checkedAreas.Clear();
            _checkedLocaciones.Clear();
            ResetearCheckSelectAll();
            CargarAlmacenes();
        }

        #endregion

        #region HELPERS

        private int ObtenerUsuarioActual()
        {
            try { return Convert.ToInt32(Persal.GlobalVars.User_ID); }
            catch { return 0; }
        }

        private string ObtenerConnectionString()
        {
            if (!string.IsNullOrEmpty(_connectionString)) return _connectionString;
            try { return new con().ConnectionString; }
            catch { return ""; }
        }

        private string GenerarNombreAuto()
            => string.Format("INV-{0}-{1}", "SUPPLY", DateTime.Today.Year);

        private int ObtenerDiasDePeriodo(int periodId)
        {
            if (_dtPeriodos == null) return 0;
            foreach (DataRow r in _dtPeriodos.Rows)
                if (Convert.ToInt32(r["Period_ID"]) == periodId)
                    return Convert.ToInt32(r["Period_Days"]);
            return 0;
        }

        private void SeleccionarPeriodoPorDias(int dias)
        {
            for (int i = 0; i < _cboPeriodo.Items.Count; i++)
            {
                var item = _cboPeriodo.Items[i] as ComboItem;
                if (item == null || item.Id == 0) continue;
                if (ObtenerDiasDePeriodo(item.Id) == dias)
                { _cboPeriodo.SelectedIndex = i; return; }
            }
            if (_cboPeriodo.Items.Count > 0) _cboPeriodo.SelectedIndex = 0;
        }

        private void CargarOpcionesColor(ComboBox cbo)
        {
            cbo.Items.Clear();
            if (_dtPeriodos != null && _dtPeriodos.Rows.Count > 0)
            {
                foreach (DataRow r in _dtPeriodos.Rows)
                {
                    string nombre = r["Color_Name"] != DBNull.Value ? r["Color_Name"].ToString() : "Color";
                    string hex = r["Color_Hex"] != DBNull.Value ? r["Color_Hex"].ToString() : "#3B82F6";
                    if (string.IsNullOrEmpty(nombre)) nombre = "Color";
                    if (string.IsNullOrEmpty(hex)) hex = "#3B82F6";
                    cbo.Items.Add(new ColorItem(nombre, hex));
                }
            }
            else
            {
                cbo.Items.Add(new ColorItem("Blue", "#3B82F6"));
            }
            cbo.DisplayMember = "Nombre";
            cbo.ValueMember = "Hex";
            if (cbo.Items.Count > 0) cbo.SelectedIndex = 0;
        }

        private ColorItem ObtenerColorItemDePeriodo(int periodId)
        {
            if (_dtPeriodos == null) return new ColorItem("Blue", "#3B82F6");
            foreach (DataRow r in _dtPeriodos.Rows)
            {
                if (Convert.ToInt32(r["Period_ID"]) != periodId) continue;
                string hex = r["Color_Hex"] != DBNull.Value ? r["Color_Hex"].ToString() : "#3B82F6";
                string nombre = r["Color_Name"] != DBNull.Value ? r["Color_Name"].ToString() : "Color";
                if (string.IsNullOrEmpty(hex)) hex = "#3B82F6";
                if (string.IsNullOrEmpty(nombre)) nombre = "Color";
                return new ColorItem(nombre, hex);
            }
            return new ColorItem("Blue", "#3B82F6");
        }

        private void SeleccionarColorEnCombo(string hex)
        {
            for (int i = 0; i < _cboColor.Items.Count; i++)
            {
                var item = _cboColor.Items[i] as ColorItem;
                if (item != null && item.Hex.Equals(hex, StringComparison.OrdinalIgnoreCase))
                { _cboColor.SelectedIndex = i; return; }
            }
        }

        private string ObtenerColorSeleccionado()
        {
            var item = _cboColor.SelectedItem as ColorItem;
            return item != null ? item.Hex : "#3B82F6";
        }

        private List<LocacionDto> ObtenerLocacionesSeleccionadas()
        {
            var lista = new List<LocacionDto>();

            if (_checkedLocaciones.Count > 0)
            {
                foreach (int locId in _checkedLocaciones)
                {
                    int areaId = ObtenerAreaDeLocacion(locId);
                    lista.Add(new LocacionDto
                    {
                        AlmacenId = _almacenFijoId,
                        AreaId = areaId > 0 ? areaId : (int?)null,
                        LocacionId = locId
                    });
                }
            }
            else if (_checkedAreas.Count > 0)
            {
                foreach (int areaId in _checkedAreas)
                    lista.Add(new LocacionDto
                    {
                        AlmacenId = _almacenFijoId,
                        AreaId = areaId,
                        LocacionId = null
                    });
            }

            return lista;
        }

        private int ObtenerAreaDeLocacion(int locacionId)
        {
            try
            {
                const string sql = "SELECT Parent_Location_ID FROM dbo.Locations WHERE Location_ID = @p1";
                using (var conn = new SqlConnection(ObtenerConnectionString()))
                using (var cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@p1", locacionId);
                    conn.Open();
                    object o = cmd.ExecuteScalar();
                    return (o == null || o == DBNull.Value) ? 0 : Convert.ToInt32(o);
                }
            }
            catch { return 0; }
        }

        private void ActualizarBadge(DataGridView dgv, int count)
        {
            var badge = dgv.Tag as Label;
            if (badge != null) badge.Text = count.ToString();
        }

        private void ActualizarTituloDetalle()
        {
            if (_lblTituloDetalle == null) return;

            if (_idSeleccionado == 0)
            {
                _lblTituloDetalle.Text = "🆕  New Schedule";
                _lblTituloDetalle.ForeColor = Color.FromArgb(5, 150, 105);
                _lblTituloDetalle.Parent.BackColor = Color.FromArgb(236, 253, 245);
            }
            else
            {
                string nombre = _txtNombre.Text.Trim();
                string fecha = _dtpProximo.Value.ToString("MM/dd/yyyy");
                string colorNombre = (_cboColor.SelectedItem as ColorItem)?.Nombre ?? "";
                string periodo = (_cboPeriodo.SelectedItem as ComboItem)?.Nombre ?? "";

                _lblTituloDetalle.Text = string.Format(
                    "✏  Editing: {0}   |   Next: {1}   |   {2}   |   {3}",
                    nombre, fecha, periodo, colorNombre);
                _lblTituloDetalle.ForeColor = Color.FromArgb(29, 78, 216);
                _lblTituloDetalle.Parent.BackColor = Color.FromArgb(239, 246, 255);
            }
        }

        private void FiltrarGrid(DataGridView dgv, string texto)
        {
            if (dgv.DataSource == null) return;
            try
            {
                var dt = dgv.DataSource as DataTable;
                if (dt == null) return;

                if (string.IsNullOrEmpty(texto))
                    dt.DefaultView.RowFilter = "";
                else
                {
                    string t = texto.Replace("'", "''").Replace("[", "[[]").Replace("]", "[]]")
                                    .Replace("%", "[%]").Replace("_", "[_]");
                    dt.DefaultView.RowFilter = string.Format("Location_Name LIKE '%{0}%'", t);
                }
            }
            catch { }
        }

        private Color ColorDesdeHex(string hex)
        {
            hex = hex.TrimStart('#');
            if (hex.Length == 6)
                return Color.FromArgb(
                    Convert.ToInt32(hex.Substring(0, 2), 16),
                    Convert.ToInt32(hex.Substring(2, 2), 16),
                    Convert.ToInt32(hex.Substring(4, 2), 16));
            return Color.FromArgb(59, 130, 246);
        }

        private Label CrearLabel(string texto) => new Label
        {
            Text = texto,
            Font = new Font("Segoe UI", 9F),
            ForeColor = Color.FromArgb(55, 65, 81),
            TextAlign = ContentAlignment.MiddleLeft,
            Dock = DockStyle.Fill,
            AutoSize = false
        };

        // ── Select All ────────────────────────────────────────────────────

        private void SeleccionarTodasLocaciones(DataGridView dgv, bool seleccionar)
        {
            if (dgv.DataSource == null) return;
            var dt = dgv.DataSource as DataTable;
            if (dt == null) return;

            foreach (DataRow r in dt.Rows)
            {
                int id = Convert.ToInt32(r["Location_ID"]);
                if (id <= 0) continue;
                r["Selected"] = seleccionar;
                if (seleccionar) _checkedLocaciones.Add(id);
                else _checkedLocaciones.Remove(id);
            }

            dgv.Refresh(); // ✅ forzar repintado
        }

        private void ResetearCheckSelectAll()
        {
            if (_chkSelectAllLocaciones == null) return;

            // Desuscribir, resetear, resuscribir
            _chkSelectAllLocaciones.CheckedChanged -= ChkSelectAll_CheckedChanged;
            _chkSelectAllLocaciones.Checked = false;
            _chkSelectAllLocaciones.CheckedChanged += ChkSelectAll_CheckedChanged;
        }

        private void EliminarLocacionesDeArea(int areaId)
        {
            // 1) Limpia HashSet en memoria (igual que antes)
            try
            {
                const string sql = "SELECT Location_ID FROM dbo.Locations WHERE Parent_Location_ID = @p1";
                using (var conn = new SqlConnection(ObtenerConnectionString()))
                using (var cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@p1", areaId);
                    conn.Open();
                    using (var reader = cmd.ExecuteReader())
                        while (reader.Read())
                            _checkedLocaciones.Remove(Convert.ToInt32(reader["Location_ID"]));
                }
            }
            catch { }

            // 2) Si hay un schedule guardado, borra también en BD
            if (_idSeleccionado > 0)
            {
                string error;
                bool ok = _repoConfig.EliminarLocacionesPorArea(_idSeleccionado, areaId, out error);
                if (!ok)
                    MessageBox.Show("Error al limpiar locaciones del área: " + error,
                        "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

    

        // ── Clases internas ───────────────────────────────────────────────

        private class ColorItem
        {
            public string Nombre { get; set; }
            public string Hex { get; set; }
            public ColorItem(string nombre, string hex) { Nombre = nombre; Hex = hex; }
            public override string ToString() { return Nombre; }
        }

        private class ComboItem
        {
            public int Id { get; set; }
            public string Nombre { get; set; }
            public ComboItem(int id, string nombre) { Id = id; Nombre = nombre; }
            public override string ToString() { return Nombre; }
        }

        #endregion

        #region ESTILOS VISUALES

        private Button CrearBotonChrome(string texto)
        {
            var b = new Button
            {
                Text = texto,
                Width = 36,
                Height = 28,
                FlatStyle = FlatStyle.Flat,
                ForeColor = Color.White,
                BackColor = Color.FromArgb(31, 41, 55),
                Cursor = Cursors.Hand,
                Margin = new Padding(4, 0, 0, 0),
                TabStop = false
            };
            b.FlatAppearance.BorderSize = 0;
            b.FlatAppearance.MouseOverBackColor = Color.FromArgb(55, 65, 81);
            b.FlatAppearance.MouseDownBackColor = Color.FromArgb(17, 24, 39);
            return b;
        }

        private void StyleButtonPrimary(Button b)
        {
            if (b == null) return;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.BackColor = Color.FromArgb(37, 99, 235);
            b.ForeColor = Color.White;
            b.Height = 40;
            b.Width = Math.Max(140, b.Width);
            b.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            b.Cursor = Cursors.Hand;
            b.FlatAppearance.MouseOverBackColor = Color.FromArgb(29, 78, 216);
            b.FlatAppearance.MouseDownBackColor = Color.FromArgb(30, 64, 175);
        }

        private void StyleButtonGhost(Button b)
        {
            if (b == null) return;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.BackColor = Color.White;
            b.ForeColor = Color.FromArgb(107, 114, 128);
            b.Height = 40;
            b.Width = Math.Max(120, b.Width);
            b.Font = new Font("Segoe UI", 9F);
            b.Cursor = Cursors.Hand;
            b.FlatAppearance.MouseOverBackColor = Color.FromArgb(249, 250, 251);
            b.FlatAppearance.MouseDownBackColor = Color.FromArgb(243, 244, 246);
        }

        private void StyleGrid(DataGridView dgv)
        {
            if (dgv == null) return;
            dgv.BorderStyle = BorderStyle.None;
            dgv.BackgroundColor = Color.White;
            dgv.GridColor = Color.FromArgb(229, 231, 235);
            dgv.EnableHeadersVisualStyles = false;
            dgv.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
            dgv.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(243, 244, 246);
            dgv.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(31, 41, 55);
            dgv.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            dgv.ColumnHeadersHeight = 34;
            dgv.DefaultCellStyle.BackColor = Color.White;
            dgv.DefaultCellStyle.ForeColor = Color.FromArgb(17, 24, 39);
            dgv.DefaultCellStyle.SelectionBackColor = Color.FromArgb(219, 234, 254);
            dgv.DefaultCellStyle.SelectionForeColor = Color.FromArgb(17, 24, 39);
            dgv.DefaultCellStyle.Font = new Font("Segoe UI", 9F);
            dgv.RowTemplate.Height = 30;
            dgv.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(249, 250, 251);
            dgv.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            dgv.RowHeadersVisible = false;
            dgv.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None;
            dgv.ScrollBars = ScrollBars.Both;
            dgv.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        }

        private void StyleControl(Control control)
        {
            var tb = control as TextBox;
            if (tb != null)
            {
                tb.Font = new Font("Segoe UI", 10F);
                tb.BackColor = Color.FromArgb(249, 250, 251);
                tb.ForeColor = Color.FromArgb(17, 24, 39);
                tb.BorderStyle = BorderStyle.FixedSingle;
                return;
            }
            var cb = control as ComboBox;
            if (cb != null)
            {
                cb.Font = new Font("Segoe UI", 10F);
                cb.BackColor = Color.FromArgb(249, 250, 251);
                cb.ForeColor = Color.FromArgb(17, 24, 39);
                cb.FlatStyle = FlatStyle.Flat;
                return;
            }
            var dtp = control as DateTimePicker;
            if (dtp != null)
            {
                dtp.Font = new Font("Segoe UI", 10F);
                dtp.BackColor = Color.FromArgb(249, 250, 251);
                dtp.ForeColor = Color.FromArgb(17, 24, 39);
            }
        }

        private GraphicsPath BuildRoundRectPath(Rectangle r, int radius)
        {
            var path = new GraphicsPath();
            int d = radius * 2;
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private void ApplyRoundedRegion(Control c, int radius)
        {
            try
            {
                if (c.Width <= 0 || c.Height <= 0) return;
                using (var path = BuildRoundRectPath(new Rectangle(0, 0, c.Width, c.Height), radius))
                    c.Region = new Region(path);
            }
            catch { }
        }

        private void AlternarMaximizado()
        {
            if (this.WindowState == FormWindowState.Maximized)
                this.WindowState = FormWindowState.Normal;
            else
            {
                this.MaximizedBounds = Screen.FromHandle(this.Handle).WorkingArea;
                this.WindowState = FormWindowState.Maximized;
            }
            if (_btnMaximizar != null)
                _btnMaximizar.Text = (this.WindowState == FormWindowState.Maximized) ? "❐" : "□";
        }

        #endregion

        #region WINDOW CHROME

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern int SendMessage(IntPtr hWnd, int Msg, int wParam, int lParam);

        private void Header_MouseDown(object sender, MouseEventArgs e)
        {
            if (this.WindowState == FormWindowState.Maximized) return;
            if (e.Button != MouseButtons.Left) return;
            ReleaseCapture();
            SendMessage(this.Handle, 0xA1, 0x2, 0);
        }

        #endregion

        #region MODERN CARD PANEL

        private class ModernCardPanel : Panel
        {
            public int Radius { get; set; } = 10;
            public Color BorderColor { get; set; } = Color.FromArgb(229, 231, 235);
            public int BorderThickness { get; set; } = 1;

            public ModernCardPanel()
            {
                this.DoubleBuffered = true;
                this.BackColor = Color.White;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                var rect = new Rectangle(0, 0, this.Width - 1, this.Height - 1);
                int d = Radius * 2;
                using (var path = new GraphicsPath())
                {
                    path.AddArc(rect.X, rect.Y, d, d, 180, 90);
                    path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
                    path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
                    path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
                    path.CloseFigure();
                    using (var pen = new Pen(BorderColor, BorderThickness))
                        e.Graphics.DrawPath(pen, path);
                }
            }
        }

        #endregion

    } // end class Physical_Count_Config

    // =========================================================================
    // DTOs
    // =========================================================================
    public class PC_ConfigDto
    {
        public int Id { get; set; }
        public string Nombre { get; set; }
        public int IntervaloDias { get; set; }
        public string ColorHex { get; set; }
        public DateTime FechaBase { get; set; }
        public DateTime ProximoInventario { get; set; }
        public int? UltimoPcId { get; set; }
        public int CreadoPor { get; set; }
        public List<LocacionDto> Locaciones { get; set; }
    }

    public class LocacionDto
    {
        public int AlmacenId { get; set; }
        public int? AreaId { get; set; }
        public int? LocacionId { get; set; }
    }

    // =========================================================================
    // PC_ConfigRepository
    // =========================================================================
    public sealed class PC_ConfigRepository
    {
        private readonly string _cs;
        private const int DEFAULT_ROOT_WAREHOUSE_ID = 3;

        public PC_ConfigRepository(string connectionString) { _cs = connectionString ?? ""; }

        private string ObtenerCs()
        {
            if (!string.IsNullOrEmpty(_cs)) return _cs;
            try { return new con().ConnectionString; }
            catch { return ""; }
        }

        public DataTable CargarProgramaciones(int creadoPor)
        {
            const string sql = @"
                SELECT c.Id, c.Nombre, c.Intervalo_Dias, c.Color_Hex,
                       c.Fecha_Base, c.Proximo_Inventario, c.Ultimo_PC_Id,
                       c.Creado_Por, c.Creado_En,
                       CASE WHEN c.Proximo_Inventario <= CAST(GETDATE() AS DATE) THEN 1 ELSE 0 END AS Vencido
                FROM dbo.PC_Config c
                WHERE c.Activo = 1 AND c.Creado_Por = @p1
                ORDER BY c.Proximo_Inventario ASC";
            return EjecutarTabla(sql, creadoPor);
        }

        public DataRow CargarProgramacion(int id)
        {
            const string sql = @"
                SELECT Id, Nombre, Intervalo_Dias, Color_Hex,
                       Fecha_Base, Proximo_Inventario, Ultimo_PC_Id, Creado_Por, Creado_En
                FROM dbo.PC_Config
                WHERE Id = @p1 AND Activo = 1";
            var dt = EjecutarTabla(sql, id);
            return dt.Rows.Count > 0 ? dt.Rows[0] : null;
        }

        public DataTable CargarLocaciones(int pcConfigId)
        {
            const string sql = @"
                SELECT PCL.Id, PCL.PC_Config_Id, PCL.Almacen_Id,
                       PCL.Area_Id, PCL.Locacion_Id,
                       L.Period_ID,
                       ISNULL(P.Period_Name,'') AS Period_Name
                FROM dbo.PC_Config_Locaciones PCL
                LEFT JOIN dbo.Locations L          ON L.Location_ID = PCL.Locacion_Id
                LEFT JOIN dbo.Physical_Count_Period P ON P.Period_ID = L.Period_ID AND P.Activo = 1
                WHERE PCL.PC_Config_Id = @p1";
            return EjecutarTabla(sql, pcConfigId);
        }

        public DataTable CargarAlmacenes()
        {
            const string sql = @"
                SELECT Location_ID, Location_Name, CAST(0 AS bit) AS Selected
                FROM dbo.Locations WHERE Location_ID = 3";
            return EjecutarTabla(sql);
        }

        public DataTable CargarAreas(int almacenId)
        {
            const string sql = @"
                SELECT Location_ID, Location_Name, CAST(0 AS bit) AS Selected
                FROM dbo.Locations
                WHERE Parent_Location_ID = @p1
                ORDER BY Location_Name";
            return EjecutarTabla(sql, almacenId);
        }

        public DataTable CargarPeriodos()
        {
            const string sql = @"
                SELECT Period_ID, Period_Name, Period_Days, Color_Hex, Color_Name
                FROM dbo.Physical_Count_Period
                WHERE Activo = 1
                ORDER BY Period_Days ASC";
            return EjecutarTabla(sql);
        }

        public DataTable CargarLocacionesPorAreas(List<int> areaIds, int periodId = 0)
        {
            if (areaIds == null || areaIds.Count == 0) return new DataTable();

            var paramNames = new List<string>();
            for (int i = 0; i < areaIds.Count; i++) paramNames.Add("@a" + i);

            string filtro = (periodId > 0) ? "AND L.Period_ID = @periodId" : "";
            string sql = string.Format(@"
                SELECT L.Location_ID, L.Location_Name,
                       CAST(0 AS bit) AS Selected,
                       L.Period_ID,
                       ISNULL(P.Period_Name,'') AS Period_Name
                FROM dbo.Locations L
                LEFT JOIN dbo.Physical_Count_Period P
                    ON P.Period_ID = L.Period_ID AND P.Activo = 1
                WHERE L.Parent_Location_ID IN ({0}) {1}
                ORDER BY L.Location_Name",
                string.Join(",", paramNames), filtro);

            var dt = new DataTable();
            using (var conn = new SqlConnection(ObtenerCs()))
            using (var cmd = new SqlCommand(sql, conn))
            {
                for (int i = 0; i < areaIds.Count; i++)
                    cmd.Parameters.AddWithValue("@a" + i, areaIds[i]);
                if (periodId > 0)
                    cmd.Parameters.AddWithValue("@periodId", periodId);
                using (var da = new SqlDataAdapter(cmd))
                    da.Fill(dt);
            }
            return dt;
        }

        public bool EliminarLocacionesPorArea(int pcConfigId, int areaId, out string error)
        {
            error = "";
            try
            {
                const string sql = @"
            DELETE PCL
            FROM dbo.PC_Config_Locaciones PCL
            INNER JOIN dbo.Locations L ON L.Location_ID = PCL.Locacion_Id
            WHERE PCL.PC_Config_Id = @p1
              AND (PCL.Area_Id = @p2 OR L.Parent_Location_ID = @p2)";

                using (var conn = new SqlConnection(ObtenerCs()))  // ✅ con connection string
                using (var cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@p1", pcConfigId);
                    cmd.Parameters.AddWithValue("@p2", areaId);
                    conn.Open();
                    cmd.ExecuteNonQuery();
                }
                return true;
            }
            catch (Exception ex) { error = ex.Message; return false; }
        }

        public bool EliminarTodasLasLocaciones(int pcConfigId, out string error)
        {
            error = "";
            try
            {
                const string sql = @"
            DELETE FROM dbo.PC_Config_Locaciones
            WHERE PC_Config_Id = @p1";

                using (var conn = new SqlConnection(ObtenerCs()))
                using (var cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@p1", pcConfigId);
                    conn.Open();
                    cmd.ExecuteNonQuery();
                }
                return true;
            }
            catch (Exception ex) { error = ex.Message; return false; }
        }

        public bool GuardarPeriodoLocacion(int locationId, int? periodId, out string error)
        {
            error = "";
            try
            {
                const string sql = "UPDATE dbo.Locations SET Period_ID = @p1 WHERE Location_ID = @p2";
                using (var conn = new SqlConnection(ObtenerCs()))
                using (var cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@p1", periodId.HasValue ? (object)periodId.Value : DBNull.Value);
                    cmd.Parameters.AddWithValue("@p2", locationId);
                    conn.Open();
                    cmd.ExecuteNonQuery();
                }
                return true;
            }
            catch (Exception ex) { error = ex.Message; return false; }
        }

        public bool Guardar(PC_ConfigDto dto, out int nuevoId, out string error)
        {
            nuevoId = 0; error = "";
            try
            {
                using (var conn = new SqlConnection(ObtenerCs()))
                {
                    conn.Open();
                    using (var tx = conn.BeginTransaction())
                    {
                        try
                        {
                            if (dto.Id == 0)
                            {
                                const string sqlIns = @"
                                    INSERT INTO dbo.PC_Config
                                        (Nombre,Intervalo_Dias,Color_Hex,Fecha_Base,
                                         Proximo_Inventario,Ultimo_PC_Id,Activo,Creado_Por,Creado_En)
                                    VALUES (@p1,@p2,@p3,@p4,@p5,NULL,1,@p6,GETDATE());
                                    SELECT SCOPE_IDENTITY();";
                                using (var cmd = new SqlCommand(sqlIns, conn, tx))
                                {
                                    cmd.Parameters.AddWithValue("@p1", dto.Nombre);
                                    cmd.Parameters.AddWithValue("@p2", dto.IntervaloDias);
                                    cmd.Parameters.AddWithValue("@p3", dto.ColorHex);
                                    cmd.Parameters.AddWithValue("@p4", dto.FechaBase);
                                    cmd.Parameters.AddWithValue("@p5", dto.ProximoInventario);
                                    cmd.Parameters.AddWithValue("@p6", dto.CreadoPor);
                                    object o = cmd.ExecuteScalar();
                                    nuevoId = (o == null || o == DBNull.Value) ? 0 : Convert.ToInt32(o);
                                }
                                dto.Id = nuevoId;
                            }
                            else
                            {
                                const string sqlUpd = @"
                                    UPDATE dbo.PC_Config
                                    SET Nombre=@p1, Intervalo_Dias=@p2, Color_Hex=@p3,
                                        Proximo_Inventario=@p4
                                    WHERE Id=@p5 AND Creado_Por=@p6";
                                using (var cmd = new SqlCommand(sqlUpd, conn, tx))
                                {
                                    cmd.Parameters.AddWithValue("@p1", dto.Nombre);
                                    cmd.Parameters.AddWithValue("@p2", dto.IntervaloDias);
                                    cmd.Parameters.AddWithValue("@p3", dto.ColorHex);
                                    cmd.Parameters.AddWithValue("@p4", dto.ProximoInventario);
                                    cmd.Parameters.AddWithValue("@p5", dto.Id);
                                    cmd.Parameters.AddWithValue("@p6", dto.CreadoPor);
                                    cmd.ExecuteNonQuery();
                                }
                            }

                            GuardarLocaciones(conn, tx, dto.Id, dto.Locaciones);
                            RegistrarLogInterno(conn, tx, dto.Id, 1, dto.CreadoPor, null);
                            tx.Commit();
                            return true;
                        }
                        catch (Exception ex) { tx.Rollback(); error = ex.Message; return false; }
                    }
                }
            }
            catch (Exception ex) { error = ex.Message; return false; }
        }

        private void GuardarLocaciones(SqlConnection conn, SqlTransaction tx,
            int pcConfigId, List<LocacionDto> locaciones)
        {
            using (var cmd = new SqlCommand(
                "DELETE FROM dbo.PC_Config_Locaciones WHERE PC_Config_Id = @p1", conn, tx))
            {
                cmd.Parameters.AddWithValue("@p1", pcConfigId);
                cmd.ExecuteNonQuery();
            }

            if (locaciones == null || locaciones.Count == 0) return;

            const string sql = @"
                INSERT INTO dbo.PC_Config_Locaciones (PC_Config_Id,Almacen_Id,Area_Id,Locacion_Id)
                VALUES (@p1,@p2,@p3,@p4)";

            foreach (var loc in locaciones)
            {
                using (var cmd = new SqlCommand(sql, conn, tx))
                {
                    cmd.Parameters.AddWithValue("@p1", pcConfigId);
                    cmd.Parameters.AddWithValue("@p2", loc.AlmacenId);
                    cmd.Parameters.AddWithValue("@p3", loc.AreaId.HasValue ? (object)loc.AreaId.Value : DBNull.Value);
                    cmd.Parameters.AddWithValue("@p4", loc.LocacionId.HasValue ? (object)loc.LocacionId.Value : DBNull.Value);
                    cmd.ExecuteNonQuery();
                }
            }
        }

        public bool Eliminar(int id, out string error)
        {
            error = "";
            try { EjecutarSinResultado("UPDATE dbo.PC_Config SET Activo = 0 WHERE Id = @p1", id); return true; }
            catch (Exception ex) { error = ex.Message; return false; }
        }

        public void RegistrarLog(int pcConfigId, byte accion, int usuarioId, int? pcIdGenerado)
        {
            try
            {
                const string sql = @"
                    INSERT INTO dbo.PC_Config_Log (PC_Config_Id,Accion,Usuario_Id,Fecha_Accion,PC_Id_Generado)
                    VALUES (@p1,@p2,@p3,GETDATE(),@p4)";
                using (var conn = new SqlConnection(ObtenerCs()))
                using (var cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@p1", pcConfigId);
                    cmd.Parameters.AddWithValue("@p2", accion);
                    cmd.Parameters.AddWithValue("@p3", usuarioId);
                    cmd.Parameters.AddWithValue("@p4", pcIdGenerado.HasValue ? (object)pcIdGenerado.Value : DBNull.Value);
                    conn.Open();
                    cmd.ExecuteNonQuery();
                }
            }
            catch { }
        }

        private void RegistrarLogInterno(SqlConnection conn, SqlTransaction tx,
            int pcConfigId, byte accion, int usuarioId, int? pcIdGenerado)
        {
            const string sql = @"
                INSERT INTO dbo.PC_Config_Log (PC_Config_Id,Accion,Usuario_Id,Fecha_Accion,PC_Id_Generado)
                VALUES (@p1,@p2,@p3,GETDATE(),@p4)";
            using (var cmd = new SqlCommand(sql, conn, tx))
            {
                cmd.Parameters.AddWithValue("@p1", pcConfigId);
                cmd.Parameters.AddWithValue("@p2", accion);
                cmd.Parameters.AddWithValue("@p3", usuarioId);
                cmd.Parameters.AddWithValue("@p4", pcIdGenerado.HasValue ? (object)pcIdGenerado.Value : DBNull.Value);
                cmd.ExecuteNonQuery();
            }
        }

        public DataTable ObtenerVencidas(int usuarioId)
        {
            const string sql = @"
                SELECT Id, Nombre, Proximo_Inventario
                FROM dbo.PC_Config
                WHERE Activo = 1 AND Creado_Por = @p1
                  AND Proximo_Inventario <= CAST(GETDATE() AS DATE)
                ORDER BY Proximo_Inventario ASC";
            return EjecutarTabla(sql, usuarioId);
        }

        public bool CrearInventarioAutomatico(int pcConfigId, int usuarioId,
         out int pcId, out string error)
        {
            pcId = 0; error = "";
            try
            {
                // 1. Cargar programación
                var row = CargarProgramacion(pcConfigId);
                if (row == null) { error = "Schedule not found."; return false; }

                int intervaloDias = Convert.ToInt32(row["Intervalo_Dias"]);
                DateTime fechaInicio = DateTime.Today;
                DateTime fechaFin = DateTime.Today.AddDays(intervaloDias);
                string fechaStr = DateTime.Today.ToString("MM/dd/yyyy");
                int warehouseId = DEFAULT_ROOT_WAREHOUSE_ID;

                // 2. Cargar locaciones
                var locaciones = CargarLocaciones(pcConfigId);
                if (locaciones.Rows.Count == 0)
                { error = "No locations assigned to this schedule."; return false; }

                int statusInicial = ObtenerStatusInicial();
                int nuevoPcId = 0;

                using (var conn = new SqlConnection(ObtenerCs()))
                {
                    conn.Open();
                    using (var tran = conn.BeginTransaction(IsolationLevel.Serializable))
                    {
                        try
                        {
                            // 3. Bloqueo de aplicación para evitar ejecuciones concurrentes
                            using (var cmdLock = new SqlCommand("sp_getapplock", conn, tran))
                            {
                                cmdLock.CommandType = CommandType.StoredProcedure;

                                cmdLock.Parameters.AddWithValue("@Resource", "CrearInventario_" + pcConfigId);
                                cmdLock.Parameters.AddWithValue("@LockMode", "Exclusive");
                                cmdLock.Parameters.AddWithValue("@LockOwner", "Transaction");
                                cmdLock.Parameters.AddWithValue("@LockTimeout", 5000);

                                // ReturnValue captura el valor que devuelve sp_getapplock
                                var returnParam = new SqlParameter("@ReturnVal", SqlDbType.Int)
                                {
                                    Direction = ParameterDirection.ReturnValue
                                };
                                cmdLock.Parameters.Add(returnParam);

                                cmdLock.ExecuteNonQuery(); // ← NonQuery, no Scalar

                                int lockResult = (int)returnParam.Value;
                                // -1 = timeout, -2 = cancelled, -3 = deadlock, -999 = error

                                if (lockResult < 0)
                                {
                                    error = "Could not acquire lock. Another process may be creating the same inventory.";
                                    tran.Rollback();
                                    return false;
                                }
                            }

                            // 4. Idempotencia: ¿ya existe un inventario hoy para esta programación?
                            using (var cmdCheck = new SqlCommand(@"
                        SELECT TOP 1 Physical_Count_ID
                        FROM   dbo.Physical_Counts
                        WHERE  Conteo_Programado        = 1
                          AND  Warehouse_Location_ID    = @WarehouseId
                          AND  CAST(Creation_Date AS DATE) = CAST(GETDATE() AS DATE)
                          AND  Physical_Count_ID IN
                               (
                                   SELECT Ultimo_PC_Id
                                   FROM   dbo.PC_Config
                                   WHERE  Id = @ConfigId
                                     AND  CAST(Ultimo_PC_Id AS NVARCHAR) IS NOT NULL
                               )", conn, tran))
                            {
                                cmdCheck.Parameters.AddWithValue("@WarehouseId", warehouseId);
                                cmdCheck.Parameters.AddWithValue("@ConfigId", pcConfigId);
                                object existing = cmdCheck.ExecuteScalar();
                                if (existing != null && existing != DBNull.Value)
                                {
                                    pcId = Convert.ToInt32(existing);
                                    error = "An inventory for this schedule was already created today.";
                                    tran.Rollback();
                                    return false;
                                }
                            }

                            // 5. Resolver áreas y locaciones (HashSet para evitar duplicados)
                            var areaGrupos = new Dictionary<int, HashSet<int>>();
                            var areaNombres = new Dictionary<int, string>();

                            foreach (DataRow loc in locaciones.Rows)
                            {
                                int areaId = loc["Area_Id"] != DBNull.Value
                                    ? Convert.ToInt32(loc["Area_Id"]) : 0;
                                if (areaId <= 0) continue;

                                if (!areaNombres.ContainsKey(areaId))
                                {
                                    using (var cmd = new SqlCommand(
                                        "SELECT Location_Name FROM dbo.Locations " +
                                        "WHERE Location_ID = @p1", conn, tran))
                                    {
                                        cmd.Parameters.AddWithValue("@p1", areaId);
                                        object o = cmd.ExecuteScalar();
                                        areaNombres[areaId] = o != null
                                            ? Convert.ToString(o)
                                            : "AREA-" + areaId;
                                    }
                                    areaGrupos[areaId] = new HashSet<int>();
                                }

                                if (loc["Locacion_Id"] != DBNull.Value)
                                {
                                    areaGrupos[areaId].Add(Convert.ToInt32(loc["Locacion_Id"]));
                                }
                                else
                                {
                                    using (var cmd = new SqlCommand(
                                        "SELECT Location_ID FROM dbo.Locations " +
                                        "WHERE Parent_Location_ID = @p1 " +
                                        "ORDER BY Location_Name", conn, tran))
                                    {
                                        cmd.Parameters.AddWithValue("@p1", areaId);
                                        using (var reader = cmd.ExecuteReader())
                                            while (reader.Read())
                                                areaGrupos[areaId].Add(
                                                    Convert.ToInt32(reader["Location_ID"]));
                                    }
                                }
                            }

                            if (areaGrupos.Count == 0)
                            {
                                error = "No areas found for the selected locations.";
                                tran.Rollback();
                                return false;
                            }

                            // 6. Nombre del inventario
                            string nombreInv = areaGrupos.Count == 1
                                ? string.Format("{0} - {1}", fechaStr,
                                    areaNombres[new List<int>(areaNombres.Keys)[0]])
                                : string.Format("{0} - General", fechaStr);

                            // 7. Insertar encabezado
                            const string sqlIns = @"
                        INSERT INTO dbo.Physical_Counts
                        (
                            Physical_Count_Type_ID, Physical_Count_List_Type_ID,
                            Default_Count_Verificator_ID, Number_of_Checks,
                            Physical_Count_Name, Start_Date, End_Date, Creation_Date,
                            Created_By_User_ID, Physical_Count_Status_ID,
                            Goal, Result, Modified_By_User_ID,
                            Warehouse_Location_ID, Conteo_Programado
                        )
                        OUTPUT INSERTED.Physical_Count_ID
                        VALUES
                        (
                            @CountTypeId, @ListTypeId, @VerificatorId, @NumChecks,
                            @Nombre, @StartDate, @EndDate, GETDATE(),
                            @UserId, @StatusId, @Goal, 0, @UserId,
                            @WarehouseId, 1
                        )";

                            using (var cmdIns = new SqlCommand(sqlIns, conn, tran))
                            {
                                cmdIns.Parameters.AddWithValue("@CountTypeId", 2);
                                cmdIns.Parameters.AddWithValue("@ListTypeId", 1);
                                cmdIns.Parameters.AddWithValue("@VerificatorId", usuarioId);
                                cmdIns.Parameters.AddWithValue("@NumChecks", 1);
                                cmdIns.Parameters.AddWithValue("@Nombre", nombreInv);
                                cmdIns.Parameters.AddWithValue("@StartDate", fechaInicio);
                                cmdIns.Parameters.AddWithValue("@EndDate", fechaFin);
                                cmdIns.Parameters.AddWithValue("@UserId", usuarioId);
                                cmdIns.Parameters.AddWithValue("@StatusId", statusInicial);
                                cmdIns.Parameters.AddWithValue("@Goal", 100.0M);
                                cmdIns.Parameters.AddWithValue("@WarehouseId", warehouseId);

                                object o = cmdIns.ExecuteScalar();
                                nuevoPcId = (o == null || o == DBNull.Value)
                                    ? 0 : Convert.ToInt32(o);
                            }

                            if (nuevoPcId <= 0)
                            {
                                error = "Could not create the inventory header.";
                                tran.Rollback();
                                return false;
                            }

                            // 8. Guardar locaciones seleccionadas
                            foreach (var kvp in areaGrupos)
                            {
                                int areaId = kvp.Key;
                                foreach (int locId in kvp.Value)
                                {
                                    using (var cmdSp = new SqlCommand(
                                        "dbo.sp_PC_SaveSelectedLocationRow", conn, tran))
                                    {
                                        cmdSp.CommandType = CommandType.StoredProcedure;
                                        cmdSp.Parameters.AddWithValue("@PhysicalCountId", nuevoPcId);
                                        cmdSp.Parameters.AddWithValue("@SelectedLocationId", locId);
                                        cmdSp.Parameters.AddWithValue("@SelectedLevel", 3);
                                        cmdSp.Parameters.AddWithValue("@EffectiveLocationId", locId);
                                        cmdSp.Parameters.AddWithValue("@EffectiveLevel", 3);
                                        cmdSp.Parameters.AddWithValue("@ParentSelectedLocationId", areaId);
                                        cmdSp.Parameters.AddWithValue("@UserId", usuarioId);
                                        cmdSp.ExecuteNonQuery();
                                    }
                                }
                            }

                            // 9. Actualizar PC_Config
                            using (var cmdUpd = new SqlCommand(@"
                        UPDATE dbo.PC_Config
                        SET Ultimo_PC_Id       = @p1,
                            Proximo_Inventario = DATEADD(day, Intervalo_Dias,
                                                 CAST(GETDATE() AS DATE))
                        WHERE Id = @p2", conn, tran))
                            {
                                cmdUpd.Parameters.AddWithValue("@p1", nuevoPcId);
                                cmdUpd.Parameters.AddWithValue("@p2", pcConfigId);
                                cmdUpd.ExecuteNonQuery();
                            }

                            // 10. Confirmar transacción
                            tran.Commit();

                            // 11. Log y resultado (fuera de la transacción, no es crítico)
                            RegistrarLog(pcConfigId, 1, usuarioId, nuevoPcId);
                            pcId = nuevoPcId;
                            return true;
                        }
                        catch
                        {
                            tran.Rollback();
                            throw;
                        }
                    }
                }
            }
            catch (Exception ex) { error = ex.Message; return false; }
        }


        private int ObtenerStatusInicial()
        {
            try
            {
                const string sql = "SELECT TOP 1 Physical_Count_Status_ID FROM Physical_Count_Statuses ORDER BY Physical_Count_Status_ID ASC";
                using (var conn = new SqlConnection(ObtenerCs()))
                using (var cmd = new SqlCommand(sql, conn))
                {
                    conn.Open();
                    object o = cmd.ExecuteScalar();
                    return (o == null || o == DBNull.Value) ? 1 : Convert.ToInt32(o);
                }
            }
            catch { return 1; }
        }

        private DataTable EjecutarTabla(string sql, params object[] args)
        {
            var dt = new DataTable();
            using (var conn = new SqlConnection(ObtenerCs()))
            using (var cmd = conn.CreateCommand())
            using (var da = new SqlDataAdapter(cmd))
            {
                cmd.CommandText = sql;
                for (int i = 0; i < args.Length; i++)
                    cmd.Parameters.AddWithValue("@p" + (i + 1), args[i] ?? DBNull.Value);
                da.Fill(dt);
            }
            return dt;
        }

        private int EjecutarEscalar(string sql, params object[] args)
        {
            using (var conn = new SqlConnection(ObtenerCs()))
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = sql;
                for (int i = 0; i < args.Length; i++)
                    cmd.Parameters.AddWithValue("@p" + (i + 1), args[i] ?? DBNull.Value);
                conn.Open();
                object o = cmd.ExecuteScalar();
                return (o == null || o == DBNull.Value) ? 0 : Convert.ToInt32(o);
            }
        }

        private void EjecutarSinResultado(string sql, params object[] args)
        {
            using (var conn = new SqlConnection(ObtenerCs()))
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = sql;
                for (int i = 0; i < args.Length; i++)
                    cmd.Parameters.AddWithValue("@p" + (i + 1), args[i] ?? DBNull.Value);
                conn.Open();
                cmd.ExecuteNonQuery();
            }
        }

    } // end class PC_ConfigRepository

} // end namespace
