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
            this.tabRateX = this.Factory.CreateRibbonTab();
            this.group1 = this.Factory.CreateRibbonGroup();
            this.group6 = this.Factory.CreateRibbonGroup();
            this.group7 = this.Factory.CreateRibbonGroup();
            this.group10 = this.Factory.CreateRibbonGroup();
            this.group9 = this.Factory.CreateRibbonGroup();
            this.group4 = this.Factory.CreateRibbonGroup();
            this.group5 = this.Factory.CreateRibbonGroup();
            this.group2 = this.Factory.CreateRibbonGroup();
            this.group3 = this.Factory.CreateRibbonGroup();
            this.label3 = this.Factory.CreateRibbonLabel();
            this.label2 = this.Factory.CreateRibbonLabel();
            this.label1 = this.Factory.CreateRibbonLabel();
            this.label4 = this.Factory.CreateRibbonLabel();
            this.tabRepository = this.Factory.CreateRibbonTab();
            this.group8 = this.Factory.CreateRibbonGroup();
            this.label5 = this.Factory.CreateRibbonLabel();
            this.label6 = this.Factory.CreateRibbonLabel();
            this.btnSubscription = this.Factory.CreateRibbonButton();
            this.splitbtnData = this.Factory.CreateRibbonSplitButton();
            this.btnDataExplorer = this.Factory.CreateRibbonButton();
            this.btnETLinspector = this.Factory.CreateRibbonButton();
            this.btnControlPanel = this.Factory.CreateRibbonButton();
            this.tglShowTabRepository = this.Factory.CreateRibbonToggleButton();
            this.mnuBOQ = this.Factory.CreateRibbonMenu();
            this.mnuMaterial = this.Factory.CreateRibbonMenu();
            this.mnuLabor = this.Factory.CreateRibbonMenu();
            this.mnuEquipment = this.Factory.CreateRibbonMenu();
            this.mnuVendor = this.Factory.CreateRibbonMenu();
            this.mnuSupplier = this.Factory.CreateRibbonMenu();
            this.mnuSubContractor = this.Factory.CreateRibbonMenu();
            this.mnuExport = this.Factory.CreateRibbonMenu();
            this.btnLiquidBitumen = this.Factory.CreateRibbonButton();
            this.btnDiesel = this.Factory.CreateRibbonButton();
            this.btnCheckUpdates = this.Factory.CreateRibbonButton();
            this.btnSyncIcons = this.Factory.CreateRibbonButton();
            this.btnLog = this.Factory.CreateRibbonButton();
            this.splitButton1 = this.Factory.CreateRibbonSplitButton();
            this.btnUserGuide = this.Factory.CreateRibbonButton();
            this.button2 = this.Factory.CreateRibbonButton();
            this.button1 = this.Factory.CreateRibbonButton();
            this.mnuDynamic = this.Factory.CreateRibbonMenu();
            this.menu2 = this.Factory.CreateRibbonMenu();
            this.button4 = this.Factory.CreateRibbonButton();
            this.button3 = this.Factory.CreateRibbonButton();
            this.btnLinkedin = this.Factory.CreateRibbonButton();
            this.btnWhatsapp = this.Factory.CreateRibbonButton();
            this.btnYouTube = this.Factory.CreateRibbonButton();
            this.btnEmail = this.Factory.CreateRibbonButton();
            this.btnGithub = this.Factory.CreateRibbonButton();
            this.btnWebsite = this.Factory.CreateRibbonButton();
            this.menu1 = this.Factory.CreateRibbonMenu();
            this.tabCodesLibrary = this.Factory.CreateRibbonTab();
            this.grpCodesLibrary = this.Factory.CreateRibbonGroup();
            this.mnuEurocode = this.Factory.CreateRibbonMenu();
            this.grpDynamic.SuspendLayout();
            this.tabRateX.SuspendLayout();
            this.group1.SuspendLayout();
            this.group6.SuspendLayout();
            this.group7.SuspendLayout();
            this.group9.SuspendLayout();
            this.group4.SuspendLayout();
            this.group5.SuspendLayout();
            this.group2.SuspendLayout();
            this.group3.SuspendLayout();
            this.tabRepository.SuspendLayout();
            this.group8.SuspendLayout();
            this.tabCodesLibrary.SuspendLayout();
            this.grpCodesLibrary.SuspendLayout();
            this.SuspendLayout();
            // 
            // grpDynamic
            // 
            this.grpDynamic.Items.Add(this.mnuMaterial);
            this.grpDynamic.Items.Add(this.mnuLabor);
            this.grpDynamic.Items.Add(this.mnuEquipment);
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
            // tabRateX
            // 
            this.tabRateX.Groups.Add(this.group1);
            this.tabRateX.Groups.Add(this.group6);
            this.tabRateX.Groups.Add(this.group7);
            this.tabRateX.Groups.Add(this.grpDynamic);
            this.tabRateX.Groups.Add(this.group10);
            this.tabRateX.Groups.Add(this.group9);
            this.tabRateX.Groups.Add(this.group4);
            this.tabRateX.Groups.Add(this.group5);
            this.tabRateX.Groups.Add(this.group2);
            this.tabRateX.Groups.Add(this.group3);
            this.tabRateX.Label = "RateX";
            this.tabRateX.Name = "tabRateX";
            this.tabRateX.Position = this.Factory.RibbonPosition.AfterOfficeId("TabHome");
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
            this.group6.Items.Add(this.label6);
            this.group6.Items.Add(this.label5);
            this.group6.Items.Add(this.ddRegion);
            this.group6.Label = "Region";
            this.group6.Name = "group6";
            // 
            // group7
            // 
            this.group7.Items.Add(this.mnuBOQ);
            this.group7.Label = "BOQ";
            this.group7.Name = "group7";
            // 
            // group10
            // 
            this.group10.Label = "Crew";
            this.group10.Name = "group10";
            // 
            // group9
            // 
            this.group9.Items.Add(this.mnuVendor);
            this.group9.Items.Add(this.mnuSupplier);
            this.group9.Label = "Procurement";
            this.group9.Name = "group9";
            // 
            // group4
            // 
            this.group4.Items.Add(this.mnuSubContractor);
            this.group4.Items.Add(this.mnuExport);
            this.group4.Label = "Third Parties";
            this.group4.Name = "group4";
            // 
            // group5
            // 
            this.group5.Items.Add(this.btnLiquidBitumen);
            this.group5.Items.Add(this.btnDiesel);
            this.group5.Label = "Hydrocarbon and Energy Hub";
            this.group5.Name = "group5";
            // 
            // group2
            // 
            this.group2.Items.Add(this.btnCheckUpdates);
            this.group2.Items.Add(this.btnSyncIcons);
            this.group2.Items.Add(this.btnLog);
            this.group2.Label = "mbiXaddin";
            this.group2.Name = "group2";
            // 
            // group3
            // 
            this.group3.Items.Add(this.splitButton1);
            this.group3.Items.Add(this.label3);
            this.group3.Items.Add(this.label2);
            this.group3.Items.Add(this.mnuDynamic);
            this.group3.Items.Add(this.menu2);
            this.group3.Items.Add(this.button4);
            this.group3.Items.Add(this.button3);
            this.group3.Items.Add(this.label1);
            this.group3.Items.Add(this.label4);
            this.group3.Items.Add(this.btnLinkedin);
            this.group3.Items.Add(this.btnWhatsapp);
            this.group3.Items.Add(this.btnYouTube);
            this.group3.Items.Add(this.btnEmail);
            this.group3.Items.Add(this.btnGithub);
            this.group3.Items.Add(this.btnWebsite);
            this.group3.Label = "Coming soon";
            this.group3.Name = "group3";
            // 
            // label3
            // 
            this.label3.Label = "Logistics";
            this.label3.Name = "label3";
            // 
            // label2
            // 
            this.label2.Label = "Inventory";
            this.label2.Name = "label2";
            // 
            // label1
            // 
            this.label1.Label = "Procurement";
            this.label1.Name = "label1";
            // 
            // label4
            // 
            this.label4.Label = "Supply Chain";
            this.label4.Name = "label4";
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
            this.group8.Items.Add(this.menu1);
            this.group8.Label = "group8";
            this.group8.Name = "group8";
            // 
            // label5
            // 
            this.label5.Label = "filter the displayed data.";
            this.label5.Name = "label5";
            // 
            // label6
            // 
            this.label6.Label = "Select a country to";
            this.label6.Name = "label6";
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
            // mnuBOQ
            // 
            this.mnuBOQ.ControlSize = Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;
            this.mnuBOQ.Dynamic = true;
            this.mnuBOQ.Label = "Standard BOQ";
            this.mnuBOQ.Name = "mnuBOQ";
            this.mnuBOQ.ShowImage = true;
            this.mnuBOQ.ItemsLoading += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.mnuDynamic_ItemsLoading);
            // 
            // mnuMaterial
            // 
            this.mnuMaterial.ControlSize = Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;
            this.mnuMaterial.Dynamic = true;
            this.mnuMaterial.Label = "Material";
            this.mnuMaterial.Name = "mnuMaterial";
            this.mnuMaterial.ShowImage = true;
            this.mnuMaterial.ItemsLoading += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.mnuDynamic_ItemsLoading);
            // 
            // mnuLabor
            // 
            this.mnuLabor.ControlSize = Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;
            this.mnuLabor.Dynamic = true;
            this.mnuLabor.Label = "Labor";
            this.mnuLabor.Name = "mnuLabor";
            this.mnuLabor.ShowImage = true;
            this.mnuLabor.ItemsLoading += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.mnuDynamic_ItemsLoading);
            // 
            // mnuEquipment
            // 
            this.mnuEquipment.ControlSize = Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;
            this.mnuEquipment.Dynamic = true;
            this.mnuEquipment.Label = "Equipment";
            this.mnuEquipment.Name = "mnuEquipment";
            this.mnuEquipment.ShowImage = true;
            this.mnuEquipment.ItemsLoading += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.mnuDynamic_ItemsLoading);
            // 
            // mnuVendor
            // 
            this.mnuVendor.Label = "Vendor";
            this.mnuVendor.Name = "mnuVendor";
            this.mnuVendor.ItemsLoading += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.mnuDynamic_ItemsLoading);
            // 
            // mnuSupplier
            // 
            this.mnuSupplier.Dynamic = true;
            this.mnuSupplier.Label = "Supplier";
            this.mnuSupplier.Name = "mnuSupplier";
            this.mnuSupplier.ItemsLoading += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.mnuDynamic_ItemsLoading);
            // 
            // mnuSubContractor
            // 
            this.mnuSubContractor.Label = "Sub-Contractor";
            this.mnuSubContractor.Name = "mnuSubContractor";
            this.mnuSubContractor.ItemsLoading += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.mnuDynamic_ItemsLoading);
            // 
            // mnuExport
            // 
            this.mnuExport.Dynamic = true;
            this.mnuExport.Label = "Tables";
            this.mnuExport.Name = "mnuExport";
            this.mnuExport.ItemsLoading += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.mnuExport_ItemsLoading);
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
            // btnCheckUpdates
            // 
            this.btnCheckUpdates.Label = "add-in Version";
            this.btnCheckUpdates.Name = "btnCheckUpdates";
            this.btnCheckUpdates.Click += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.btnCheckUpdates_Click);
            // 
            // btnSyncIcons
            // 
            this.btnSyncIcons.Label = "icon Version";
            this.btnSyncIcons.Name = "btnSyncIcons";
            this.btnSyncIcons.Click += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.btnSyncIcons_Click);
            // 
            // btnLog
            // 
            this.btnLog.Label = "Log";
            this.btnLog.Name = "btnLog";
            this.btnLog.Click += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.btnLog_Click);
            // 
            // splitButton1
            // 
            this.splitButton1.Items.Add(this.btnUserGuide);
            this.splitButton1.Items.Add(this.button2);
            this.splitButton1.Items.Add(this.button1);
            this.splitButton1.Label = "Coming Soon";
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
            // mnuDynamic
            // 
            this.mnuDynamic.Dynamic = true;
            this.mnuDynamic.Label = "Standard Menu Dynamic";
            this.mnuDynamic.Name = "mnuDynamic";
            this.mnuDynamic.ShowImage = true;
            this.mnuDynamic.ShowLabel = false;
            this.mnuDynamic.ItemsLoading += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.mnuDynamic_ItemsLoading);
            // 
            // menu2
            // 
            this.menu2.Dynamic = true;
            this.menu2.Label = "menu2";
            this.menu2.Name = "menu2";
            this.menu2.ItemsLoading += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.mnuGARBBOQ_ItemsLoading);
            // 
            // button4
            // 
            this.button4.Label = "button4";
            this.button4.Name = "button4";
            // 
            // button3
            // 
            this.button3.Label = "button3";
            this.button3.Name = "button3";
            // 
            // btnLinkedin
            // 
            this.btnLinkedin.Label = "Linkedin";
            this.btnLinkedin.Name = "btnLinkedin";
            this.btnLinkedin.ShowLabel = false;
            // 
            // btnWhatsapp
            // 
            this.btnWhatsapp.Label = "Whatsapp";
            this.btnWhatsapp.Name = "btnWhatsapp";
            this.btnWhatsapp.ShowLabel = false;
            // 
            // btnYouTube
            // 
            this.btnYouTube.Label = "YouTube";
            this.btnYouTube.Name = "btnYouTube";
            this.btnYouTube.ShowLabel = false;
            // 
            // btnEmail
            // 
            this.btnEmail.Label = "Email";
            this.btnEmail.Name = "btnEmail";
            this.btnEmail.ShowLabel = false;
            // 
            // btnGithub
            // 
            this.btnGithub.Label = "Github";
            this.btnGithub.Name = "btnGithub";
            this.btnGithub.ShowLabel = false;
            // 
            // btnWebsite
            // 
            this.btnWebsite.Label = "Website";
            this.btnWebsite.Name = "btnWebsite";
            this.btnWebsite.ShowLabel = false;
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
            // tabCodesLibrary
            //
            this.tabCodesLibrary.Groups.Add(this.grpCodesLibrary);
            this.tabCodesLibrary.Label = "Codes Library";
            this.tabCodesLibrary.Name = "tabCodesLibrary";
            //
            // grpCodesLibrary
            //
            this.grpCodesLibrary.Items.Add(this.mnuEurocode);
            this.grpCodesLibrary.Label = "Eurocode";
            this.grpCodesLibrary.Name = "grpCodesLibrary";
            //
            // mnuEurocode
            //
            this.mnuEurocode.ControlSize = Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;
            this.mnuEurocode.Dynamic = true;
            this.mnuEurocode.Label = "Eurocodes";
            this.mnuEurocode.Name = "mnuEurocode";
            this.mnuEurocode.ShowImage = true;
            this.mnuEurocode.Tag = "T_EUROCODE_LIB";
            this.mnuEurocode.ItemsLoading += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.mnuLibrary_ItemsLoading);
            //
            // mbiXRibbon
            //
            this.Name = "mbiXRibbon";
            this.RibbonType = "Microsoft.Excel.Workbook";
            this.Tabs.Add(this.tabRateX);
            this.Tabs.Add(this.tabRepository);
            this.Tabs.Add(this.tabCodesLibrary);
            this.Load += new Microsoft.Office.Tools.Ribbon.RibbonUIEventHandler(this.mbiXRibbon_Load);
            this.grpDynamic.ResumeLayout(false);
            this.grpDynamic.PerformLayout();
            this.tabRateX.ResumeLayout(false);
            this.tabRateX.PerformLayout();
            this.group1.ResumeLayout(false);
            this.group1.PerformLayout();
            this.group6.ResumeLayout(false);
            this.group6.PerformLayout();
            this.group7.ResumeLayout(false);
            this.group7.PerformLayout();
            this.group9.ResumeLayout(false);
            this.group9.PerformLayout();
            this.group4.ResumeLayout(false);
            this.group4.PerformLayout();
            this.group5.ResumeLayout(false);
            this.group5.PerformLayout();
            this.group2.ResumeLayout(false);
            this.group2.PerformLayout();
            this.group3.ResumeLayout(false);
            this.group3.PerformLayout();
            this.tabRepository.ResumeLayout(false);
            this.tabRepository.PerformLayout();
            this.group8.ResumeLayout(false);
            this.group8.PerformLayout();
            this.tabCodesLibrary.ResumeLayout(false);
            this.tabCodesLibrary.PerformLayout();
            this.grpCodesLibrary.ResumeLayout(false);
            this.grpCodesLibrary.PerformLayout();
            this.ResumeLayout(false);

        }

        #endregion
        // Fields:
        internal Microsoft.Office.Tools.Ribbon.RibbonGroup grpDynamic;
        internal Microsoft.Office.Tools.Ribbon.RibbonDropDown ddRegion;
        internal Microsoft.Office.Tools.Ribbon.RibbonMenu mnuDynamic;



        internal Microsoft.Office.Tools.Ribbon.RibbonTab tabRateX;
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
        internal Microsoft.Office.Tools.Ribbon.RibbonGroup group5;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton btnDiesel;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton btnLiquidBitumen;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton btnDataExplorer;
        internal Microsoft.Office.Tools.Ribbon.RibbonGroup group6;
        internal Microsoft.Office.Tools.Ribbon.RibbonToggleButton tglShowTabRepository;
        internal Microsoft.Office.Tools.Ribbon.RibbonTab tabRepository;
        internal Microsoft.Office.Tools.Ribbon.RibbonTab tabCodesLibrary;
        internal Microsoft.Office.Tools.Ribbon.RibbonGroup grpCodesLibrary;
        internal Microsoft.Office.Tools.Ribbon.RibbonMenu mnuEurocode;
        internal Microsoft.Office.Tools.Ribbon.RibbonGroup group8;
        internal Microsoft.Office.Tools.Ribbon.RibbonMenu mnuMaterial;
        internal Microsoft.Office.Tools.Ribbon.RibbonMenu mnuLabor;
        internal Microsoft.Office.Tools.Ribbon.RibbonMenu mnuEquipment;
        internal Microsoft.Office.Tools.Ribbon.RibbonMenu mnuVendor;
        internal Microsoft.Office.Tools.Ribbon.RibbonMenu mnuSupplier;
        internal Microsoft.Office.Tools.Ribbon.RibbonMenu mnuSubContractor;
        internal Microsoft.Office.Tools.Ribbon.RibbonMenu mnuBOQ;
        internal Microsoft.Office.Tools.Ribbon.RibbonMenu menu1;
        internal Microsoft.Office.Tools.Ribbon.RibbonGroup group4;
        internal Microsoft.Office.Tools.Ribbon.RibbonGroup group9;
        internal Microsoft.Office.Tools.Ribbon.RibbonLabel label1;
        internal Microsoft.Office.Tools.Ribbon.RibbonLabel label3;
        internal Microsoft.Office.Tools.Ribbon.RibbonLabel label2;
        internal Microsoft.Office.Tools.Ribbon.RibbonLabel label4;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton btnLog;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton button3;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton button4;
        internal Microsoft.Office.Tools.Ribbon.RibbonMenu menu2;
        internal Microsoft.Office.Tools.Ribbon.RibbonGroup group7;
        internal Microsoft.Office.Tools.Ribbon.RibbonGroup group10;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton btnLinkedin;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton btnGithub;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton btnWebsite;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton btnEmail;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton btnWhatsapp;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton btnYouTube;
        internal Microsoft.Office.Tools.Ribbon.RibbonLabel label6;
        internal Microsoft.Office.Tools.Ribbon.RibbonLabel label5;
    }

    partial class ThisRibbonCollection
    {
        internal mbiXRibbon mbiXRibbon
        {
            get { return this.GetRibbon<mbiXRibbon>(); }
        }
    }
}