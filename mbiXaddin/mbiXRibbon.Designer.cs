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
            this.mnuMaterial = this.Factory.CreateRibbonMenu();
            this.mnuLabor = this.Factory.CreateRibbonMenu();
            this.mnuEquipment = this.Factory.CreateRibbonMenu();
            this.ddRegion = this.Factory.CreateRibbonDropDown();
            this.tabRateX = this.Factory.CreateRibbonTab();
            this.group1 = this.Factory.CreateRibbonGroup();
            this.btnSubscription = this.Factory.CreateRibbonButton();
            this.splitbtnData = this.Factory.CreateRibbonSplitButton();
            this.btnDataExplorer = this.Factory.CreateRibbonButton();
            this.btnETLinspector = this.Factory.CreateRibbonButton();
            this.tglShowTabRepository = this.Factory.CreateRibbonToggleButton();
            this.group6 = this.Factory.CreateRibbonGroup();
            this.group7 = this.Factory.CreateRibbonGroup();
            this.mnuBOQ = this.Factory.CreateRibbonMenu();
            this.group10 = this.Factory.CreateRibbonGroup();
            this.group9 = this.Factory.CreateRibbonGroup();
            this.mnuVendor = this.Factory.CreateRibbonMenu();
            this.mnuSupplier = this.Factory.CreateRibbonMenu();
            this.group4 = this.Factory.CreateRibbonGroup();
            this.mnuSubContractor = this.Factory.CreateRibbonMenu();
            this.group5 = this.Factory.CreateRibbonGroup();
            this.btnLiquidBitumen = this.Factory.CreateRibbonButton();
            this.btnDiesel = this.Factory.CreateRibbonButton();
            this.group2 = this.Factory.CreateRibbonGroup();
            this.btnCheckUpdates = this.Factory.CreateRibbonButton();
            this.btnSyncIcons = this.Factory.CreateRibbonButton();
            this.btnLog = this.Factory.CreateRibbonButton();
            this.group3 = this.Factory.CreateRibbonGroup();
            this.mnuExport = this.Factory.CreateRibbonMenu();
            this.btnLinkedin = this.Factory.CreateRibbonButton();
            this.btnWhatsapp = this.Factory.CreateRibbonButton();
            this.btnYouTube = this.Factory.CreateRibbonButton();
            this.btnEmail = this.Factory.CreateRibbonButton();
            this.btnGithub = this.Factory.CreateRibbonButton();
            this.btnWebsite = this.Factory.CreateRibbonButton();
            this.tabRepository = this.Factory.CreateRibbonTab();
            this.group8 = this.Factory.CreateRibbonGroup();
            this.mnuRepository = this.Factory.CreateRibbonMenu();
            this.grpCodesLibrary = this.Factory.CreateRibbonGroup();
            this.mnuEurocode = this.Factory.CreateRibbonMenu();
            this.group11 = this.Factory.CreateRibbonGroup();
            this.mnuEgypt = this.Factory.CreateRibbonMenu();
            this.group12 = this.Factory.CreateRibbonGroup();
            this.mnuSaudiArabia = this.Factory.CreateRibbonMenu();
            this.mnuUnitedArabEmirates = this.Factory.CreateRibbonMenu();
            this.mnuOman = this.Factory.CreateRibbonMenu();
            this.mnuKuwait = this.Factory.CreateRibbonMenu();
            this.mnuQatar = this.Factory.CreateRibbonMenu();
            this.mnuBahrain = this.Factory.CreateRibbonMenu();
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
            this.grpCodesLibrary.SuspendLayout();
            this.group11.SuspendLayout();
            this.group12.SuspendLayout();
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
            // tglShowTabRepository
            // 
            this.tglShowTabRepository.Label = "Repository";
            this.tglShowTabRepository.Name = "tglShowTabRepository";
            this.tglShowTabRepository.Click += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.tglShowTabRepository_Click);
            // 
            // group6
            // 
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
            // mnuBOQ
            // 
            this.mnuBOQ.ControlSize = Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;
            this.mnuBOQ.Dynamic = true;
            this.mnuBOQ.Label = "Standard BOQ";
            this.mnuBOQ.Name = "mnuBOQ";
            this.mnuBOQ.ShowImage = true;
            this.mnuBOQ.ItemsLoading += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.mnuDynamic_ItemsLoading);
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
            // group4
            // 
            this.group4.Items.Add(this.mnuSubContractor);
            this.group4.Label = "Third Parties";
            this.group4.Name = "group4";
            // 
            // mnuSubContractor
            // 
            this.mnuSubContractor.Label = "Sub-Contractor";
            this.mnuSubContractor.Name = "mnuSubContractor";
            this.mnuSubContractor.ItemsLoading += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.mnuDynamic_ItemsLoading);
            // 
            // group5
            // 
            this.group5.Items.Add(this.btnLiquidBitumen);
            this.group5.Items.Add(this.btnDiesel);
            this.group5.Label = "Hydrocarbon and Energy Hub";
            this.group5.Name = "group5";
            // 
            // btnLiquidBitumen
            // 
            this.btnLiquidBitumen.ControlSize = Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;
            this.btnLiquidBitumen.Label = "Liquid Bitumen";
            this.btnLiquidBitumen.Name = "btnLiquidBitumen";
            this.btnLiquidBitumen.ShowImage = true;
            // 
            // btnDiesel
            // 
            this.btnDiesel.ControlSize = Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;
            this.btnDiesel.Label = "Diesel";
            this.btnDiesel.Name = "btnDiesel";
            this.btnDiesel.ShowImage = true;
            // 
            // group2
            // 
            this.group2.Items.Add(this.btnCheckUpdates);
            this.group2.Items.Add(this.btnSyncIcons);
            this.group2.Items.Add(this.btnLog);
            this.group2.Label = "mbiX add-in";
            this.group2.Name = "group2";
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
            // group3
            // 
            this.group3.Items.Add(this.mnuExport);
            this.group3.Items.Add(this.btnLinkedin);
            this.group3.Items.Add(this.btnWhatsapp);
            this.group3.Items.Add(this.btnYouTube);
            this.group3.Items.Add(this.btnEmail);
            this.group3.Items.Add(this.btnGithub);
            this.group3.Items.Add(this.btnWebsite);
            this.group3.Label = "Coming soon";
            this.group3.Name = "group3";
            // 
            // mnuExport
            // 
            this.mnuExport.Dynamic = true;
            this.mnuExport.Label = "Update Table";
            this.mnuExport.Name = "mnuExport";
            this.mnuExport.ShowImage = true;
            this.mnuExport.ItemsLoading += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.mnuExport_ItemsLoading);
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
            // tabRepository
            // 
            this.tabRepository.Groups.Add(this.group8);
            this.tabRepository.Groups.Add(this.grpCodesLibrary);
            this.tabRepository.Groups.Add(this.group11);
            this.tabRepository.Groups.Add(this.group12);
            this.tabRepository.Label = "Repository";
            this.tabRepository.Name = "tabRepository";
            this.tabRepository.Position = this.Factory.RibbonPosition.BeforeOfficeId("TabInsert");
            this.tabRepository.Visible = false;
            // 
            // group8
            // 
            this.group8.Items.Add(this.mnuRepository);
            this.group8.Label = "Repository";
            this.group8.Name = "group8";
            // 
            // mnuRepository
            // 
            this.mnuRepository.ControlSize = Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;
            this.mnuRepository.Dynamic = true;
            this.mnuRepository.Label = "Repository";
            this.mnuRepository.Name = "mnuRepository";
            this.mnuRepository.ShowImage = true;
            this.mnuRepository.ItemsLoading += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.mnuDynamic_ItemsLoading);
            // 
            // grpCodesLibrary
            // 
            this.grpCodesLibrary.Items.Add(this.mnuEurocode);
            this.grpCodesLibrary.Label = "Codes Library";
            this.grpCodesLibrary.Name = "grpCodesLibrary";
            // 
            // mnuEurocode
            // 
            this.mnuEurocode.ControlSize = Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;
            this.mnuEurocode.Dynamic = true;
            this.mnuEurocode.Label = "Eurocodes";
            this.mnuEurocode.Name = "mnuEurocode";
            this.mnuEurocode.ShowImage = true;
            this.mnuEurocode.ItemsLoading += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.mnuDynamic_ItemsLoading);
            // 
            // group11
            // 
            this.group11.Items.Add(this.mnuEgypt);
            this.group11.Label = "Egypt | مصر";
            this.group11.Name = "group11";
            // 
            // mnuEgypt
            // 
            this.mnuEgypt.ControlSize = Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;
            this.mnuEgypt.Dynamic = true;
            this.mnuEgypt.Label = "Egypt";
            this.mnuEgypt.Name = "mnuEgypt";
            this.mnuEgypt.ShowImage = true;
            this.mnuEgypt.ItemsLoading += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.mnuDynamic_ItemsLoading);
            // 
            // group12
            // 
            this.group12.Items.Add(this.mnuSaudiArabia);
            this.group12.Items.Add(this.mnuUnitedArabEmirates);
            this.group12.Items.Add(this.mnuKuwait);
            this.group12.Items.Add(this.mnuQatar);
            this.group12.Items.Add(this.mnuBahrain);
            this.group12.Items.Add(this.mnuOman);
            this.group12.Label = "Gulf Cooperation Council | مجلس التعاون الخليجي";
            this.group12.Name = "group12";
            // 
            // mnuSaudiArabia
            // 
            this.mnuSaudiArabia.ControlSize = Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;
            this.mnuSaudiArabia.Dynamic = true;
            this.mnuSaudiArabia.Label = "Saudi Arabia";
            this.mnuSaudiArabia.Name = "mnuSaudiArabia";
            this.mnuSaudiArabia.ShowImage = true;
            this.mnuSaudiArabia.ItemsLoading += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.mnuDynamic_ItemsLoading);
            // 
            // mnuUnitedArabEmirates
            // 
            this.mnuUnitedArabEmirates.ControlSize = Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;
            this.mnuUnitedArabEmirates.Dynamic = true;
            this.mnuUnitedArabEmirates.Label = "United Arab Emirates";
            this.mnuUnitedArabEmirates.Name = "mnuUnitedArabEmirates";
            this.mnuUnitedArabEmirates.ShowImage = true;
            this.mnuUnitedArabEmirates.ItemsLoading += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.mnuDynamic_ItemsLoading);
            // 
            // mnuOman
            // 
            this.mnuOman.ControlSize = Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;
            this.mnuOman.Dynamic = true;
            this.mnuOman.Label = "Oman";
            this.mnuOman.Name = "mnuOman";
            this.mnuOman.ShowImage = true;
            this.mnuOman.ItemsLoading += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.mnuDynamic_ItemsLoading);
            // 
            // mnuKuwait
            // 
            this.mnuKuwait.ControlSize = Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;
            this.mnuKuwait.Dynamic = true;
            this.mnuKuwait.Label = "Kuwait";
            this.mnuKuwait.Name = "mnuKuwait";
            this.mnuKuwait.ShowImage = true;
            this.mnuKuwait.ItemsLoading += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.mnuDynamic_ItemsLoading);
            // 
            // mnuQatar
            // 
            this.mnuQatar.ControlSize = Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;
            this.mnuQatar.Dynamic = true;
            this.mnuQatar.Label = "Qatar";
            this.mnuQatar.Name = "mnuQatar";
            this.mnuQatar.ShowImage = true;
            this.mnuQatar.ItemsLoading += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.mnuDynamic_ItemsLoading);
            // 
            // mnuBahrain
            // 
            this.mnuBahrain.ControlSize = Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;
            this.mnuBahrain.Dynamic = true;
            this.mnuBahrain.Label = "Bahrain";
            this.mnuBahrain.Name = "mnuBahrain";
            this.mnuBahrain.ShowImage = true;
            this.mnuBahrain.ItemsLoading += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.mnuDynamic_ItemsLoading);
            // 
            // mbiXRibbon
            // 
            this.Name = "mbiXRibbon";
            this.RibbonType = "Microsoft.Excel.Workbook";
            this.Tabs.Add(this.tabRateX);
            this.Tabs.Add(this.tabRepository);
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
            this.grpCodesLibrary.ResumeLayout(false);
            this.grpCodesLibrary.PerformLayout();
            this.group11.ResumeLayout(false);
            this.group11.PerformLayout();
            this.group12.ResumeLayout(false);
            this.group12.PerformLayout();
            this.ResumeLayout(false);

        }

        #endregion
        // Fields:
        internal Microsoft.Office.Tools.Ribbon.RibbonGroup grpDynamic;
        internal Microsoft.Office.Tools.Ribbon.RibbonDropDown ddRegion;



        internal Microsoft.Office.Tools.Ribbon.RibbonTab tabRateX;
        internal Microsoft.Office.Tools.Ribbon.RibbonGroup group1;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton btnSubscription;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton btnCheckUpdates;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton btnSyncIcons;
        internal Microsoft.Office.Tools.Ribbon.RibbonGroup group2;
        internal Microsoft.Office.Tools.Ribbon.RibbonSplitButton splitbtnData;
        internal Microsoft.Office.Tools.Ribbon.RibbonGroup group3;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton btnETLinspector;
        internal Microsoft.Office.Tools.Ribbon.RibbonMenu mnuExport;
        internal Microsoft.Office.Tools.Ribbon.RibbonGroup group5;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton btnDiesel;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton btnLiquidBitumen;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton btnDataExplorer;
        internal Microsoft.Office.Tools.Ribbon.RibbonGroup group6;
        internal Microsoft.Office.Tools.Ribbon.RibbonToggleButton tglShowTabRepository;
        internal Microsoft.Office.Tools.Ribbon.RibbonTab tabRepository;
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
        internal Microsoft.Office.Tools.Ribbon.RibbonMenu mnuRepository;
        internal Microsoft.Office.Tools.Ribbon.RibbonGroup group4;
        internal Microsoft.Office.Tools.Ribbon.RibbonGroup group9;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton btnLog;
        internal Microsoft.Office.Tools.Ribbon.RibbonGroup group7;
        internal Microsoft.Office.Tools.Ribbon.RibbonGroup group10;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton btnLinkedin;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton btnGithub;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton btnWebsite;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton btnEmail;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton btnWhatsapp;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton btnYouTube;
        internal Microsoft.Office.Tools.Ribbon.RibbonGroup group11;
        internal Microsoft.Office.Tools.Ribbon.RibbonMenu mnuEgypt;
        internal Microsoft.Office.Tools.Ribbon.RibbonGroup group12;
        internal Microsoft.Office.Tools.Ribbon.RibbonMenu mnuSaudiArabia;
        internal Microsoft.Office.Tools.Ribbon.RibbonMenu mnuUnitedArabEmirates;
        internal Microsoft.Office.Tools.Ribbon.RibbonMenu mnuKuwait;
        internal Microsoft.Office.Tools.Ribbon.RibbonMenu mnuQatar;
        internal Microsoft.Office.Tools.Ribbon.RibbonMenu mnuBahrain;
        internal Microsoft.Office.Tools.Ribbon.RibbonMenu mnuOman;
    }

    partial class ThisRibbonCollection
    {
        internal mbiXRibbon mbiXRibbon
        {
            get { return this.GetRibbon<mbiXRibbon>(); }
        }
    }
}