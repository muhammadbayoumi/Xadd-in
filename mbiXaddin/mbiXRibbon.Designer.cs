namespace mbiXaddin
{
    partial class mbiXRibbon : Microsoft.Office.Tools.Ribbon.RibbonBase
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        public mbiXRibbon()
            : base(Globals.Factory.GetRibbonFactory())
        {
            InitializeComponent();
        }

        /// <summary> 
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Component Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            this.grpDynamic = this.Factory.CreateRibbonGroup();
            this.ddRegion = this.Factory.CreateRibbonDropDown();
            this.RateX = this.Factory.CreateRibbonTab();
            this.group1 = this.Factory.CreateRibbonGroup();
            this.group6 = this.Factory.CreateRibbonGroup();
            this.separator1 = this.Factory.CreateRibbonSeparator();
            this.group7 = this.Factory.CreateRibbonGroup();
            this.group5 = this.Factory.CreateRibbonGroup();
            this.group4 = this.Factory.CreateRibbonGroup();
            this.group2 = this.Factory.CreateRibbonGroup();
            this.group3 = this.Factory.CreateRibbonGroup();
            this.tabRepository = this.Factory.CreateRibbonTab();
            this.group8 = this.Factory.CreateRibbonGroup();
            this.btnSubscription = this.Factory.CreateRibbonButton();
            this.splitbtnData = this.Factory.CreateRibbonSplitButton();
            this.btnDataExplorer = this.Factory.CreateRibbonButton();
            this.btnETLinspector = this.Factory.CreateRibbonButton();
            this.btnControlPanel = this.Factory.CreateRibbonButton();
            this.tglShowTabRepository = this.Factory.CreateRibbonToggleButton();
            this.mnuDynamic = this.Factory.CreateRibbonMenu();
            this.mnuMaterial = this.Factory.CreateRibbonMenu();
            this.mnuLabor = this.Factory.CreateRibbonMenu();
            this.mnuEquipment = this.Factory.CreateRibbonMenu();
            this.menu10 = this.Factory.CreateRibbonMenu();
            this.menu11 = this.Factory.CreateRibbonMenu();
            this.menu12 = this.Factory.CreateRibbonMenu();
            this.btnLiquidBitumen = this.Factory.CreateRibbonButton();
            this.btnDiesel = this.Factory.CreateRibbonButton();
            this.menu1 = this.Factory.CreateRibbonMenu();
            this.btnCheckUpdates = this.Factory.CreateRibbonButton();
            this.btnSyncIcons = this.Factory.CreateRibbonButton();
            this.button3 = this.Factory.CreateRibbonButton();
            this.menu2 = this.Factory.CreateRibbonMenu();
            this.menu4 = this.Factory.CreateRibbonMenu();
            this.menu3 = this.Factory.CreateRibbonMenu();
            this.splitButton1 = this.Factory.CreateRibbonSplitButton();
            this.btnUserGuide = this.Factory.CreateRibbonButton();
            this.button2 = this.Factory.CreateRibbonButton();
            this.button1 = this.Factory.CreateRibbonButton();
            this.mnuExport = this.Factory.CreateRibbonMenu();
            this.menu5 = this.Factory.CreateRibbonMenu();
            this.menu6 = this.Factory.CreateRibbonMenu();
            this.grpDynamic.SuspendLayout();
            this.RateX.SuspendLayout();
            this.group1.SuspendLayout();
            this.group6.SuspendLayout();
            this.group5.SuspendLayout();
            this.group4.SuspendLayout();
            this.group2.SuspendLayout();
            this.group3.SuspendLayout();
            this.tabRepository.SuspendLayout();
            this.SuspendLayout();
            // 
            // grpDynamic
            // 
            this.grpDynamic.Items.Add(this.mnuMaterial);
            this.grpDynamic.Items.Add(this.mnuLabor);
            this.grpDynamic.Items.Add(this.mnuEquipment);
            this.grpDynamic.Items.Add(this.menu10);
            this.grpDynamic.Items.Add(this.menu11);
            this.grpDynamic.Items.Add(this.menu12);
            this.grpDynamic.Label = "Resources";
            this.grpDynamic.Name = "grpDynamic";
            // 
            // ddRegion
            // 
            this.ddRegion.Label = "Region";
            this.ddRegion.Name = "ddRegion";
            this.ddRegion.ShowLabel = false;
            this.ddRegion.SizeString = "WWWWWWWWWWW";
            this.ddRegion.SelectionChanged += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.ddRegion_SelectionChanged);
            // 
            // RateX
            // 
            this.RateX.Groups.Add(this.group1);
            this.RateX.Groups.Add(this.group6);
            this.RateX.Groups.Add(this.grpDynamic);
            this.RateX.Groups.Add(this.group7);
            this.RateX.Groups.Add(this.group5);
            this.RateX.Groups.Add(this.group4);
            this.RateX.Groups.Add(this.group2);
            this.RateX.Groups.Add(this.group3);
            this.RateX.Label = "RateX";
            this.RateX.Name = "RateX";
            this.RateX.Position = this.Factory.RibbonPosition.AfterOfficeId("TabHome");
            // 
            // group1
            // 
            this.group1.Items.Add(this.btnSubscription);
            this.group1.Items.Add(this.splitbtnData);
            this.group1.Items.Add(this.tglShowTabRepository);
            this.group1.Label = "Profile";
            this.group1.Name = "group1";
            // 
            // group6
            // 
            this.group6.Items.Add(this.ddRegion);
            this.group6.Items.Add(this.separator1);
            this.group6.Items.Add(this.mnuDynamic);
            this.group6.Label = "Region";
            this.group6.Name = "group6";
            // 
            // separator1
            // 
            this.separator1.Name = "separator1";
            // 
            // group7
            // 
            this.group7.Label = "group7";
            this.group7.Name = "group7";
            // 
            // group5
            // 
            this.group5.Items.Add(this.btnLiquidBitumen);
            this.group5.Items.Add(this.btnDiesel);
            this.group5.Label = "Hydrocarbon and Energy Hub";
            this.group5.Name = "group5";
            // 
            // group4
            // 
            this.group4.Items.Add(this.menu1);
            this.group4.Label = "Repository";
            this.group4.Name = "group4";
            // 
            // group2
            // 
            this.group2.Items.Add(this.btnCheckUpdates);
            this.group2.Items.Add(this.btnSyncIcons);
            this.group2.Label = "mbiXaddin";
            this.group2.Name = "group2";
            // 
            // group3
            // 
            this.group3.Items.Add(this.button3);
            this.group3.Items.Add(this.menu2);
            this.group3.Items.Add(this.menu4);
            this.group3.Items.Add(this.menu3);
            this.group3.Items.Add(this.splitButton1);
            this.group3.Items.Add(this.mnuExport);
            this.group3.Items.Add(this.menu5);
            this.group3.Items.Add(this.menu6);
            this.group3.Label = "Coming soon";
            this.group3.Name = "group3";
            // 
            // tabRepository
            // 
            this.tabRepository.Groups.Add(this.group8);
            this.tabRepository.Label = "Repository";
            this.tabRepository.Name = "tabRepository";
            this.tabRepository.Position = this.Factory.RibbonPosition.BeforeOfficeId("TabInsert");
            this.tabRepository.Visible = false;
            // 
            // group8
            // 
            this.group8.Label = "group8";
            this.group8.Name = "group8";
            // 
            // btnSubscription
            // 
            this.btnSubscription.Label = "Subscription";
            this.btnSubscription.Name = "btnSubscription";
            this.btnSubscription.Click += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.btnSubscription_Click);
            // 
            // splitbtnData
            // 
            this.splitbtnData.Items.Add(this.btnDataExplorer);
            this.splitbtnData.Items.Add(this.btnETLinspector);
            this.splitbtnData.Items.Add(this.btnControlPanel);
            this.splitbtnData.Label = "Data";
            this.splitbtnData.Name = "splitbtnData";
            this.splitbtnData.Click += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.splitbtnData_Click);
            // 
            // btnDataExplorer
            // 
            this.btnDataExplorer.Label = "Data Explorer";
            this.btnDataExplorer.Name = "btnDataExplorer";
            this.btnDataExplorer.ShowImage = true;
            this.btnDataExplorer.Click += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.btnDataExplorer_Click);
            // 
            // btnETLinspector
            // 
            this.btnETLinspector.Label = "ETL inspector";
            this.btnETLinspector.Name = "btnETLinspector";
            this.btnETLinspector.ShowImage = true;
            this.btnETLinspector.Click += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.btnETLinspector_Click);
            // 
            // btnControlPanel
            // 
            this.btnControlPanel.Label = "Control Panel";
            this.btnControlPanel.Name = "btnControlPanel";
            this.btnControlPanel.ShowImage = true;
            this.btnControlPanel.Click += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.btnControlPanel_Click);
            // 
            // tglShowTabRepository
            // 
            this.tglShowTabRepository.Label = "Repository";
            this.tglShowTabRepository.Name = "tglShowTabRepository";
            this.tglShowTabRepository.Click += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.tglShowTabRepository_Click);
            // 
            // mnuDynamic
            // 
            this.mnuDynamic.ControlSize = Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;
            this.mnuDynamic.Dynamic = true;
            this.mnuDynamic.Label = "Standard BOQs";
            this.mnuDynamic.Name = "mnuDynamic";
            this.mnuDynamic.ShowImage = true;
            this.mnuDynamic.ItemsLoading += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.mnuDynamic_ItemsLoading);
            // 
            // mnuMaterial
            // 
            this.mnuMaterial.ControlSize = Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;
            this.mnuMaterial.Dynamic = true;
            this.mnuMaterial.Label = "Material";
            this.mnuMaterial.Name = "mnuMaterial";
            this.mnuMaterial.ShowImage = true;
            // 
            // mnuLabor
            // 
            this.mnuLabor.ControlSize = Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;
            this.mnuLabor.Dynamic = true;
            this.mnuLabor.Label = "Labor";
            this.mnuLabor.Name = "mnuLabor";
            this.mnuLabor.ShowImage = true;
            // 
            // mnuEquipment
            // 
            this.mnuEquipment.ControlSize = Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;
            this.mnuEquipment.Dynamic = true;
            this.mnuEquipment.Label = "Equipment";
            this.mnuEquipment.Name = "mnuEquipment";
            this.mnuEquipment.ShowImage = true;
            // 
            // menu10
            // 
            this.menu10.Label = "Vendor";
            this.menu10.Name = "menu10";
            // 
            // menu11
            // 
            this.menu11.Label = "Supplier";
            this.menu11.Name = "menu11";
            // 
            // menu12
            // 
            this.menu12.Label = "Sub-Contractor";
            this.menu12.Name = "menu12";
            // 
            // btnLiquidBitumen
            // 
            this.btnLiquidBitumen.ControlSize = Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;
            this.btnLiquidBitumen.Label = "Liquid Bitumen";
            this.btnLiquidBitumen.Name = "btnLiquidBitumen";
            this.btnLiquidBitumen.ShowImage = true;
            this.btnLiquidBitumen.Click += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.btnLiquidBitumen_Click);
            // 
            // btnDiesel
            // 
            this.btnDiesel.ControlSize = Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;
            this.btnDiesel.Label = "Diesel";
            this.btnDiesel.Name = "btnDiesel";
            this.btnDiesel.ShowImage = true;
            this.btnDiesel.Click += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.btnDiesel_Click);
            // 
            // menu1
            // 
            this.menu1.ControlSize = Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;
            this.menu1.Dynamic = true;
            this.menu1.Label = "Repository";
            this.menu1.Name = "menu1";
            this.menu1.ShowImage = true;
            this.menu1.ItemsLoading += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.MyDynamicMenu_ItemsLoading);
            // 
            // btnCheckUpdates
            // 
            this.btnCheckUpdates.Label = "Update";
            this.btnCheckUpdates.Name = "btnCheckUpdates";
            this.btnCheckUpdates.Click += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.btnCheckUpdates_Click);
            // 
            // btnSyncIcons
            // 
            this.btnSyncIcons.Label = "Icons";
            this.btnSyncIcons.Name = "btnSyncIcons";
            this.btnSyncIcons.Click += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.btnSyncIcons_Click);
            // 
            // button3
            // 
            this.button3.Label = "button3";
            this.button3.Name = "button3";
            this.button3.Click += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.button3_Click);
            // 
            // menu2
            // 
            this.menu2.ControlSize = Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;
            this.menu2.Dynamic = true;
            this.menu2.Label = "Labor";
            this.menu2.Name = "menu2";
            this.menu2.ShowImage = true;
            this.menu2.ItemsLoading += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.mnuDynamic_ItemsLoading);
            // 
            // menu4
            // 
            this.menu4.Dynamic = true;
            this.menu4.Label = "Vendor";
            this.menu4.Name = "menu4";
            this.menu4.ShowImage = true;
            this.menu4.ItemsLoading += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.mnuDynamic_ItemsLoading);
            // 
            // menu3
            // 
            this.menu3.ControlSize = Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;
            this.menu3.Dynamic = true;
            this.menu3.Label = "Equipment";
            this.menu3.Name = "menu3";
            this.menu3.ShowImage = true;
            this.menu3.ItemsLoading += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.mnuDynamic_ItemsLoading);
            // 
            // splitButton1
            // 
            this.splitButton1.Items.Add(this.btnUserGuide);
            this.splitButton1.Items.Add(this.button2);
            this.splitButton1.Items.Add(this.button1);
            this.splitButton1.Label = "53";
            this.splitButton1.Name = "splitButton1";
            // 
            // btnUserGuide
            // 
            this.btnUserGuide.Label = "User Guide";
            this.btnUserGuide.Name = "btnUserGuide";
            this.btnUserGuide.ShowImage = true;
            this.btnUserGuide.Click += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.btnUserGuide_Click);
            // 
            // button2
            // 
            this.button2.Label = "button2";
            this.button2.Name = "button2";
            this.button2.ShowImage = true;
            // 
            // button1
            // 
            this.button1.Label = "button1";
            this.button1.Name = "button1";
            this.button1.ShowImage = true;
            // 
            // mnuExport
            // 
            this.mnuExport.Dynamic = true;
            this.mnuExport.Label = "Tables";
            this.mnuExport.Name = "mnuExport";
            this.mnuExport.ItemsLoading += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.mnuExport_ItemsLoading);
            // 
            // menu5
            // 
            this.menu5.Dynamic = true;
            this.menu5.Label = "Supplier";
            this.menu5.Name = "menu5";
            this.menu5.ShowImage = true;
            this.menu5.ItemsLoading += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.mnuDynamic_ItemsLoading);
            // 
            // menu6
            // 
            this.menu6.Dynamic = true;
            this.menu6.Label = "Tender";
            this.menu6.Name = "menu6";
            this.menu6.ShowImage = true;
            this.menu6.ItemsLoading += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.mnuDynamic_ItemsLoading);
            // 
            // mbiXRibbon
            // 
            this.Name = "mbiXRibbon";
            this.RibbonType = "Microsoft.Excel.Workbook";
            this.Tabs.Add(this.RateX);
            this.Tabs.Add(this.tabRepository);
            this.Load += new Microsoft.Office.Tools.Ribbon.RibbonUIEventHandler(this.mbiXRibbon_Load);
            this.grpDynamic.ResumeLayout(false);
            this.grpDynamic.PerformLayout();
            this.RateX.ResumeLayout(false);
            this.RateX.PerformLayout();
            this.group1.ResumeLayout(false);
            this.group1.PerformLayout();
            this.group6.ResumeLayout(false);
            this.group6.PerformLayout();
            this.group5.ResumeLayout(false);
            this.group5.PerformLayout();
            this.group4.ResumeLayout(false);
            this.group4.PerformLayout();
            this.group2.ResumeLayout(false);
            this.group2.PerformLayout();
            this.group3.ResumeLayout(false);
            this.group3.PerformLayout();
            this.tabRepository.ResumeLayout(false);
            this.tabRepository.PerformLayout();
            this.ResumeLayout(false);

        }

        #endregion
        // Fields:
        internal Microsoft.Office.Tools.Ribbon.RibbonGroup grpDynamic;
        internal Microsoft.Office.Tools.Ribbon.RibbonDropDown ddRegion;
        internal Microsoft.Office.Tools.Ribbon.RibbonMenu mnuDynamic;



        internal Microsoft.Office.Tools.Ribbon.RibbonTab RateX;
        internal Microsoft.Office.Tools.Ribbon.RibbonGroup group1;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton btnSubscription;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton btnCheckUpdates;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton btnSyncIcons;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton button1;
        internal Microsoft.Office.Tools.Ribbon.RibbonGroup group2;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton button2;
        internal Microsoft.Office.Tools.Ribbon.RibbonSplitButton splitbtnData;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton btnControlPanel;
        internal Microsoft.Office.Tools.Ribbon.RibbonGroup group3;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton btnUserGuide;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton btnETLinspector;
        internal Microsoft.Office.Tools.Ribbon.RibbonSplitButton splitButton1;
        internal Microsoft.Office.Tools.Ribbon.RibbonMenu mnuExport;
        internal Microsoft.Office.Tools.Ribbon.RibbonMenu menu1;
        internal Microsoft.Office.Tools.Ribbon.RibbonGroup group4;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton button3;
        internal Microsoft.Office.Tools.Ribbon.RibbonGroup group5;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton btnDiesel;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton btnLiquidBitumen;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton btnDataExplorer;
        internal Microsoft.Office.Tools.Ribbon.RibbonGroup group6;
        internal Microsoft.Office.Tools.Ribbon.RibbonGroup group7;
        internal Microsoft.Office.Tools.Ribbon.RibbonMenu menu3;
        internal Microsoft.Office.Tools.Ribbon.RibbonMenu menu2;
        internal Microsoft.Office.Tools.Ribbon.RibbonMenu menu4;
        internal Microsoft.Office.Tools.Ribbon.RibbonMenu menu5;
        internal Microsoft.Office.Tools.Ribbon.RibbonMenu menu6;
        internal Microsoft.Office.Tools.Ribbon.RibbonToggleButton tglShowTabRepository;
        internal Microsoft.Office.Tools.Ribbon.RibbonTab tabRepository;
        internal Microsoft.Office.Tools.Ribbon.RibbonGroup group8;
        internal Microsoft.Office.Tools.Ribbon.RibbonSeparator separator1;
        internal Microsoft.Office.Tools.Ribbon.RibbonMenu mnuMaterial;
        internal Microsoft.Office.Tools.Ribbon.RibbonMenu mnuLabor;
        internal Microsoft.Office.Tools.Ribbon.RibbonMenu mnuEquipment;
        internal Microsoft.Office.Tools.Ribbon.RibbonMenu menu10;
        internal Microsoft.Office.Tools.Ribbon.RibbonMenu menu11;
        internal Microsoft.Office.Tools.Ribbon.RibbonMenu menu12;
    }

    partial class ThisRibbonCollection
    {        internal mbiXRibbon mbiXRibbon
        {
            get { return this.GetRibbon<mbiXRibbon>(); }
        }
    }
}
