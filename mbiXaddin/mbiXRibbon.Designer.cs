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
            this.tglShowTabModule = this.Factory.CreateRibbonToggleButton();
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
            this.splitDiesel = this.Factory.CreateRibbonSplitButton();
            this.splitDieselView1 = this.Factory.CreateRibbonButton();
            this.splitDieselView2 = this.Factory.CreateRibbonButton();
            this.splitDieselView3 = this.Factory.CreateRibbonButton();
            this.splitDieselView4 = this.Factory.CreateRibbonButton();
            this.splitDieselView5 = this.Factory.CreateRibbonButton();
            this.splitFuel = this.Factory.CreateRibbonSplitButton();
            this.splitFuelView1 = this.Factory.CreateRibbonButton();
            this.splitFuelSeparator1 = this.Factory.CreateRibbonSeparator();
            this.splitFuelView2 = this.Factory.CreateRibbonButton();
            this.splitFuelView3 = this.Factory.CreateRibbonButton();
            this.splitFuelSeparator2 = this.Factory.CreateRibbonSeparator();
            this.splitFuelView4 = this.Factory.CreateRibbonButton();
            this.splitFuelView5 = this.Factory.CreateRibbonButton();
            this.group2 = this.Factory.CreateRibbonGroup();
            this.btnCheckUpdates = this.Factory.CreateRibbonButton();
            this.btnSyncIcons = this.Factory.CreateRibbonButton();
            this.btnSyncAssets = this.Factory.CreateRibbonButton();
            this.btnLog = this.Factory.CreateRibbonButton();
            this.mnuNotifications = this.Factory.CreateRibbonMenu();
            this.grpNotifications = this.Factory.CreateRibbonGroup();
            this.grpConsole = this.Factory.CreateRibbonGroup();
            this.mnuExport = this.Factory.CreateRibbonMenu();
            this.btnLinkedin = this.Factory.CreateRibbonButton();
            this.btnWhatsapp = this.Factory.CreateRibbonButton();
            this.btnYouTube = this.Factory.CreateRibbonButton();
            this.btnEmail = this.Factory.CreateRibbonButton();
            this.btnGithub = this.Factory.CreateRibbonButton();
            this.btnWebsite = this.Factory.CreateRibbonButton();
            this.btnWebWindow = this.Factory.CreateRibbonButton();
            this.tabRepository = this.Factory.CreateRibbonTab();
            this.group8 = this.Factory.CreateRibbonGroup();
            this.mnuRepository = this.Factory.CreateRibbonMenu();
            this.grpCodesLibrary = this.Factory.CreateRibbonGroup();
            this.tabModule = this.Factory.CreateRibbonTab();
            this.grpStationX = this.Factory.CreateRibbonGroup();
            this.btnStationX = this.Factory.CreateRibbonButton();
            this.grpRebarX = this.Factory.CreateRibbonGroup();
            this.btnRebarX = this.Factory.CreateRibbonButton();
            this.mnuEurocode = this.Factory.CreateRibbonMenu();
            this.mnuAashto = this.Factory.CreateRibbonMenu();
            this.mnuSbc = this.Factory.CreateRibbonMenu();
            this.mnuShc = this.Factory.CreateRibbonMenu();
            this.mnuScd = this.Factory.CreateRibbonMenu();
            this.mnuRics = this.Factory.CreateRibbonMenu();
            this.mnuGuides = this.Factory.CreateRibbonMenu();
            this.group11 = this.Factory.CreateRibbonGroup();
            this.mnuEgypt = this.Factory.CreateRibbonMenu();
            this.grpSaudiArabia = this.Factory.CreateRibbonGroup();
            this.mnuSaudiArabia = this.Factory.CreateRibbonMenu();
            this.sepSA_1 = this.Factory.CreateRibbonSeparator();
            this.mnuSA_BuildingMaterialsPriceList = this.Factory.CreateRibbonMenu();
            this.grpUnitedArabEmirates = this.Factory.CreateRibbonGroup();
            this.mnuUnitedArabEmirates = this.Factory.CreateRibbonMenu();
            this.grpKuwait = this.Factory.CreateRibbonGroup();
            this.mnuKuwait = this.Factory.CreateRibbonMenu();
            this.grpQatar = this.Factory.CreateRibbonGroup();
            this.mnuQatar = this.Factory.CreateRibbonMenu();
            this.grpBahrain = this.Factory.CreateRibbonGroup();
            this.mnuBahrain = this.Factory.CreateRibbonMenu();
            this.grpOman = this.Factory.CreateRibbonGroup();
            this.mnuOman = this.Factory.CreateRibbonMenu();
            this.grpEG_Housing = this.Factory.CreateRibbonGroup();
            this.mnuEG_BuildingMaterialsPriceList = this.Factory.CreateRibbonMenu();
            this.mnuEG_BusinessDirectory = this.Factory.CreateRibbonMenu();
            this.grpEG_CompensationRates = this.Factory.CreateRibbonGroup();
            this.mnuEG_CompensationRates = this.Factory.CreateRibbonMenu();
            this.tabEgypt = this.Factory.CreateRibbonTab();
            this.tabGCC = this.Factory.CreateRibbonTab();
            this.grpFirstRunSetup = this.Factory.CreateRibbonGroup();
            this.btnFirstRunSetup = this.Factory.CreateRibbonButton();
            this.lblFirstRunSetupStatus = this.Factory.CreateRibbonLabel();
            this.lblFirstRunSetupDetail = this.Factory.CreateRibbonLabel();
            this.grpDynamic.SuspendLayout();
            this.tabRateX.SuspendLayout();
            this.group1.SuspendLayout();
            this.group6.SuspendLayout();
            this.group7.SuspendLayout();
            this.group9.SuspendLayout();
            this.group4.SuspendLayout();
            this.group5.SuspendLayout();
            this.group2.SuspendLayout();
            this.grpNotifications.SuspendLayout();
            this.grpConsole.SuspendLayout();
            this.tabRepository.SuspendLayout();
            this.group8.SuspendLayout();
            this.grpCodesLibrary.SuspendLayout();
            this.tabModule.SuspendLayout();
            this.grpStationX.SuspendLayout();
            this.grpRebarX.SuspendLayout();
            this.group11.SuspendLayout();
            this.grpSaudiArabia.SuspendLayout();
            this.grpUnitedArabEmirates.SuspendLayout();
            this.grpKuwait.SuspendLayout();
            this.grpQatar.SuspendLayout();
            this.grpBahrain.SuspendLayout();
            this.grpOman.SuspendLayout();
            this.grpEG_Housing.SuspendLayout();
            this.grpEG_CompensationRates.SuspendLayout();
            this.tabEgypt.SuspendLayout();
            this.tabGCC.SuspendLayout();
            this.grpFirstRunSetup.SuspendLayout();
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
            this.tabRateX.Groups.Add(this.grpNotifications);
            this.tabRateX.Groups.Add(this.grpConsole);
            this.tabRateX.Groups.Add(this.grpFirstRunSetup);
            this.tabRateX.Label = "RateX";
            this.tabRateX.Name = "tabRateX";
            this.tabRateX.Position = this.Factory.RibbonPosition.AfterOfficeId("TabHome");
            // 
            // group1
            // 
            this.group1.Items.Add(this.btnSubscription);
            this.group1.Items.Add(this.splitbtnData);
            this.group1.Items.Add(this.tglShowTabRepository);
            this.group1.Items.Add(this.tglShowTabModule);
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
            // tglShowTabModule
            // 
            this.tglShowTabModule.Label = "Module";
            this.tglShowTabModule.Name = "tglShowTabModule";
            this.tglShowTabModule.Visible = false;
            this.tglShowTabModule.Click += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.tglShowTabModule_Click);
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
            this.mnuVendor.Dynamic = true;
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
            this.mnuSubContractor.Dynamic = true;
            this.mnuSubContractor.Label = "Sub-Contractor";
            this.mnuSubContractor.Name = "mnuSubContractor";
            this.mnuSubContractor.ItemsLoading += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.mnuDynamic_ItemsLoading);
            // 
            // group5
            // 
            this.group5.Items.Add(this.btnLiquidBitumen);
            this.group5.Items.Add(this.splitDiesel);
            this.group5.Items.Add(this.splitFuel);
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
            // splitDiesel
            // 
            this.splitDiesel.ControlSize = Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;
            this.splitDiesel.Items.Add(this.splitDieselView1);
            this.splitDiesel.Items.Add(this.splitDieselView2);
            this.splitDiesel.Items.Add(this.splitDieselView3);
            this.splitDiesel.Items.Add(this.splitDieselView4);
            this.splitDiesel.Items.Add(this.splitDieselView5);
            this.splitDiesel.Label = "Diesel";
            this.splitDiesel.Name = "splitDiesel";
            this.splitDiesel.Visible = false;
            // 
            // splitDieselView1
            // 
            this.splitDieselView1.Label = "View 1";
            this.splitDieselView1.Name = "splitDieselView1";
            this.splitDieselView1.ShowImage = true;
            this.splitDieselView1.Visible = false;
            // 
            // splitDieselView2
            // 
            this.splitDieselView2.Label = "View 2";
            this.splitDieselView2.Name = "splitDieselView2";
            this.splitDieselView2.ShowImage = true;
            this.splitDieselView2.Visible = false;
            // 
            // splitDieselView3
            // 
            this.splitDieselView3.Label = "View 3";
            this.splitDieselView3.Name = "splitDieselView3";
            this.splitDieselView3.ShowImage = true;
            this.splitDieselView3.Visible = false;
            // 
            // splitDieselView4
            // 
            this.splitDieselView4.Label = "View 4";
            this.splitDieselView4.Name = "splitDieselView4";
            this.splitDieselView4.ShowImage = true;
            this.splitDieselView4.Visible = false;
            // 
            // splitDieselView5
            // 
            this.splitDieselView5.Label = "View 5";
            this.splitDieselView5.Name = "splitDieselView5";
            this.splitDieselView5.ShowImage = true;
            this.splitDieselView5.Visible = false;
            // 
            // splitFuel
            // 
            this.splitFuel.ControlSize = Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;
            this.splitFuel.Items.Add(this.splitFuelView1);
            this.splitFuel.Items.Add(this.splitFuelSeparator1);
            this.splitFuel.Items.Add(this.splitFuelView2);
            this.splitFuel.Items.Add(this.splitFuelView3);
            this.splitFuel.Items.Add(this.splitFuelSeparator2);
            this.splitFuel.Items.Add(this.splitFuelView4);
            this.splitFuel.Items.Add(this.splitFuelView5);
            this.splitFuel.Label = "Fuel";
            this.splitFuel.Name = "splitFuel";
            this.splitFuel.Visible = false;
            // 
            // splitFuelView1
            // 
            this.splitFuelView1.Label = "View 1";
            this.splitFuelView1.Name = "splitFuelView1";
            this.splitFuelView1.ShowImage = true;
            this.splitFuelView1.Visible = false;
            // 
            // splitFuelSeparator1
            // 
            this.splitFuelSeparator1.Name = "splitFuelSeparator1";
            // 
            // splitFuelView2
            // 
            this.splitFuelView2.Label = "View 2";
            this.splitFuelView2.Name = "splitFuelView2";
            this.splitFuelView2.ShowImage = true;
            this.splitFuelView2.Visible = false;
            // 
            // splitFuelView3
            // 
            this.splitFuelView3.Label = "View 3";
            this.splitFuelView3.Name = "splitFuelView3";
            this.splitFuelView3.ShowImage = true;
            this.splitFuelView3.Visible = false;
            // 
            // splitFuelSeparator2
            // 
            this.splitFuelSeparator2.Name = "splitFuelSeparator2";
            // 
            // splitFuelView4
            // 
            this.splitFuelView4.Label = "View 4";
            this.splitFuelView4.Name = "splitFuelView4";
            this.splitFuelView4.ShowImage = true;
            this.splitFuelView4.Visible = false;
            // 
            // splitFuelView5
            // 
            this.splitFuelView5.Label = "View 5";
            this.splitFuelView5.Name = "splitFuelView5";
            this.splitFuelView5.ShowImage = true;
            this.splitFuelView5.Visible = false;
            // 
            // group2
            // 
            this.group2.Items.Add(this.btnCheckUpdates);
            this.group2.Items.Add(this.btnSyncIcons);
            this.group2.Items.Add(this.btnSyncAssets);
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
            // btnSyncAssets
            // 
            this.btnSyncAssets.Label = "Get Assets";
            this.btnSyncAssets.Name = "btnSyncAssets";
            this.btnSyncAssets.ShowImage = true;
            // 
            // btnLog
            // 
            this.btnLog.Label = "Log";
            this.btnLog.Name = "btnLog";
            this.btnLog.Click += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.btnLog_Click);
            // 
            // mnuNotifications
            // 
            this.mnuNotifications.Dynamic = true;
            this.mnuNotifications.Enabled = false;
            this.mnuNotifications.Label = "Notifications";
            this.mnuNotifications.Name = "mnuNotifications";
            this.mnuNotifications.ShowImage = true;
            //
            // grpNotifications
            //
            this.grpNotifications.Items.Add(this.mnuNotifications);
            this.grpNotifications.Label = "Notifications";
            this.grpNotifications.Name = "grpNotifications";
            //
            // grpConsole
            //
            this.grpConsole.Items.Add(this.btnLog);
            this.grpConsole.Items.Add(this.btnETLinspector);
            this.grpConsole.Items.Add(this.btnDataExplorer);
            this.grpConsole.Items.Add(this.mnuExport);
            this.grpConsole.Items.Add(this.btnLinkedin);
            this.grpConsole.Items.Add(this.btnWhatsapp);
            this.grpConsole.Items.Add(this.btnYouTube);
            this.grpConsole.Items.Add(this.btnEmail);
            this.grpConsole.Items.Add(this.btnGithub);
            this.grpConsole.Items.Add(this.btnWebsite);
            this.grpConsole.Label = "Console";
            this.grpConsole.Name = "grpConsole";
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
            // grpFirstRunSetup
            // 
            this.grpFirstRunSetup.Items.Add(this.btnFirstRunSetup);
            this.grpFirstRunSetup.Items.Add(this.lblFirstRunSetupStatus);
            this.grpFirstRunSetup.Items.Add(this.lblFirstRunSetupDetail);
            this.grpFirstRunSetup.Label = "Setup";
            this.grpFirstRunSetup.Name = "grpFirstRunSetup";
            this.grpFirstRunSetup.Visible = false;
            // 
            // btnFirstRunSetup
            // 
            this.btnFirstRunSetup.ControlSize = Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;
            this.btnFirstRunSetup.Enabled = false;
            this.btnFirstRunSetup.Label = "Setting up...";
            this.btnFirstRunSetup.Name = "btnFirstRunSetup";
            this.btnFirstRunSetup.OfficeImageId = "RefreshAll";
            this.btnFirstRunSetup.ScreenTip = "Set up mbiX add-in";
            this.btnFirstRunSetup.ShowImage = true;
            this.btnFirstRunSetup.Click += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.btnFirstRunSetup_Click);
            // 
            // lblFirstRunSetupStatus
            // 
            this.lblFirstRunSetupStatus.Label = "[□□□□□□□□□□] 0%";
            this.lblFirstRunSetupStatus.Name = "lblFirstRunSetupStatus";
            // 
            // lblFirstRunSetupDetail
            // 
            this.lblFirstRunSetupDetail.Label = "Downloading icons and data";
            this.lblFirstRunSetupDetail.Name = "lblFirstRunSetupDetail";
            // 
            // tabRepository
            // 
            this.tabRepository.Groups.Add(this.group8);
            this.tabRepository.Groups.Add(this.grpCodesLibrary);
            this.tabRepository.Label = "Repository";
            this.tabRepository.Name = "tabRepository";
            this.tabRepository.Position = this.Factory.RibbonPosition.BeforeOfficeId("TabInsert");
            this.tabRepository.Visible = false;
            // 
            // tabModule
            // 
            this.tabModule.Groups.Add(this.grpStationX);
            this.tabModule.Groups.Add(this.grpRebarX);
            this.tabModule.Label = "Module";
            this.tabModule.Name = "tabModule";
            this.tabModule.Position = this.Factory.RibbonPosition.BeforeOfficeId("TabInsert");
            this.tabModule.Visible = false;
            // 
            // grpStationX
            // 
            this.grpStationX.Items.Add(this.btnStationX);
            this.grpStationX.Label = "StationX";
            this.grpStationX.Name = "grpStationX";
            this.grpStationX.Visible = false;
            // 
            // btnStationX
            // 
            this.btnStationX.ControlSize = Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;
            this.btnStationX.Label = "StationX";
            this.btnStationX.Name = "btnStationX";
            this.btnStationX.ShowImage = true;
            // 
            // grpRebarX
            // 
            this.grpRebarX.Items.Add(this.btnRebarX);
            this.grpRebarX.Items.Add(this.btnWebWindow);
            this.grpRebarX.Label = "RebarX";
            this.grpRebarX.Name = "grpRebarX";
            this.grpRebarX.Visible = false;
            // 
            // btnRebarX
            // 
            this.btnRebarX.ControlSize = Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;
            this.btnRebarX.Label = "RebarX";
            this.btnRebarX.Name = "btnRebarX";
            this.btnRebarX.ShowImage = true;
            // 
            // btnWebWindow
            // 
            this.btnWebWindow.ControlSize = Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;
            this.btnWebWindow.Label = "New window";
            this.btnWebWindow.Name = "btnWebWindow";
            this.btnWebWindow.OfficeImageId = "WindowNew";
            this.btnWebWindow.ScreenTip = "RebarX in its new window";
            this.btnWebWindow.ShowImage = true;
            this.btnWebWindow.SuperTip = "Opens the new window, which is still being built. The RebarX button beside it still opens today's window.";
            this.btnWebWindow.Click += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.btnWebWindow_Click);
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
            this.grpCodesLibrary.Items.Add(this.mnuAashto);
            this.grpCodesLibrary.Items.Add(this.mnuSbc);
            this.grpCodesLibrary.Items.Add(this.mnuShc);
            this.grpCodesLibrary.Items.Add(this.mnuScd);
            this.grpCodesLibrary.Items.Add(this.mnuRics);
            this.grpCodesLibrary.Items.Add(this.mnuGuides);
            this.grpCodesLibrary.Label = "Codes && Standards";
            this.grpCodesLibrary.Name = "grpCodesLibrary";
            // 
            // mnuEurocode
            // 
            this.mnuEurocode.ControlSize = Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;
            this.mnuEurocode.Dynamic = true;
            this.mnuEurocode.Label = "Eurocode";
            this.mnuEurocode.Name = "mnuEurocode";
            this.mnuEurocode.ShowImage = true;
            this.mnuEurocode.ItemsLoading += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.mnuDynamic_ItemsLoading);
            // 
            // mnuAashto
            // 
            this.mnuAashto.ControlSize = Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;
            this.mnuAashto.Dynamic = true;
            this.mnuAashto.Label = "AASHTO";
            this.mnuAashto.Name = "mnuAashto";
            this.mnuAashto.ShowImage = true;
            this.mnuAashto.ItemsLoading += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.mnuDynamic_ItemsLoading);
            // 
            // mnuSbc
            // 
            this.mnuSbc.ControlSize = Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;
            this.mnuSbc.Dynamic = true;
            this.mnuSbc.Label = "SBC";
            this.mnuSbc.Name = "mnuSbc";
            this.mnuSbc.ShowImage = true;
            this.mnuSbc.ItemsLoading += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.mnuDynamic_ItemsLoading);
            // 
            // mnuShc
            // 
            this.mnuShc.ControlSize = Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;
            this.mnuShc.Dynamic = true;
            this.mnuShc.Label = "SHC";
            this.mnuShc.Name = "mnuShc";
            this.mnuShc.ShowImage = true;
            this.mnuShc.ItemsLoading += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.mnuDynamic_ItemsLoading);
            // 
            // mnuScd
            // 
            this.mnuScd.ControlSize = Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;
            this.mnuScd.Dynamic = true;
            this.mnuScd.Label = "Saudi Civil Defense";
            this.mnuScd.Name = "mnuScd";
            this.mnuScd.ShowImage = true;
            this.mnuScd.ItemsLoading += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.mnuDynamic_ItemsLoading);
            // 
            // mnuRics
            // 
            this.mnuRics.ControlSize = Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;
            this.mnuRics.Dynamic = true;
            this.mnuRics.Label = "RICS";
            this.mnuRics.Name = "mnuRics";
            this.mnuRics.ShowImage = true;
            this.mnuRics.ItemsLoading += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.mnuDynamic_ItemsLoading);
            // 
            // mnuGuides
            // 
            this.mnuGuides.ControlSize = Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;
            this.mnuGuides.Dynamic = true;
            this.mnuGuides.Label = "Guides && Books";
            this.mnuGuides.Name = "mnuGuides";
            this.mnuGuides.ShowImage = true;
            this.mnuGuides.ItemsLoading += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.mnuDynamic_ItemsLoading);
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
            // grpSaudiArabia
            // 
            this.grpSaudiArabia.Items.Add(this.mnuSaudiArabia);
            this.grpSaudiArabia.Items.Add(this.sepSA_1);
            this.grpSaudiArabia.Items.Add(this.mnuSA_BuildingMaterialsPriceList);
            this.grpSaudiArabia.Label = "Saudi Arabia | المملكة العربية السعودية";
            this.grpSaudiArabia.Name = "grpSaudiArabia";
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
            // sepSA_1
            // 
            this.sepSA_1.Name = "sepSA_1";
            // 
            // mnuSA_BuildingMaterialsPriceList
            // 
            this.mnuSA_BuildingMaterialsPriceList.ControlSize = Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;
            this.mnuSA_BuildingMaterialsPriceList.Dynamic = true;
            this.mnuSA_BuildingMaterialsPriceList.Label = "Building materials price list | نشرة أسعار مواد البناء";
            this.mnuSA_BuildingMaterialsPriceList.Name = "mnuSA_BuildingMaterialsPriceList";
            this.mnuSA_BuildingMaterialsPriceList.ShowImage = true;
            this.mnuSA_BuildingMaterialsPriceList.ItemsLoading += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.mnuDynamic_ItemsLoading);
            // 
            // grpUnitedArabEmirates
            // 
            this.grpUnitedArabEmirates.Items.Add(this.mnuUnitedArabEmirates);
            this.grpUnitedArabEmirates.Label = "UAE | الإمارات";
            this.grpUnitedArabEmirates.Name = "grpUnitedArabEmirates";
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
            // grpKuwait
            // 
            this.grpKuwait.Items.Add(this.mnuKuwait);
            this.grpKuwait.Label = "Kuwait | الكويت";
            this.grpKuwait.Name = "grpKuwait";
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
            // grpQatar
            // 
            this.grpQatar.Items.Add(this.mnuQatar);
            this.grpQatar.Label = "Qatar | قطر";
            this.grpQatar.Name = "grpQatar";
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
            // grpBahrain
            // 
            this.grpBahrain.Items.Add(this.mnuBahrain);
            this.grpBahrain.Label = "Bahrain | البحرين";
            this.grpBahrain.Name = "grpBahrain";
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
            // grpOman
            // 
            this.grpOman.Items.Add(this.mnuOman);
            this.grpOman.Label = "Oman | عُمان";
            this.grpOman.Name = "grpOman";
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
            // grpEG_Housing
            // 
            this.grpEG_Housing.Items.Add(this.mnuEG_BuildingMaterialsPriceList);
            this.grpEG_Housing.Items.Add(this.mnuEG_BusinessDirectory);
            this.grpEG_Housing.Label = "وزارة الاسكان والمرافق والمجتمعات العمرانية";
            this.grpEG_Housing.Name = "grpEG_Housing";
            // 
            // mnuEG_BuildingMaterialsPriceList
            // 
            this.mnuEG_BuildingMaterialsPriceList.ControlSize = Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;
            this.mnuEG_BuildingMaterialsPriceList.Dynamic = true;
            this.mnuEG_BuildingMaterialsPriceList.Label = "Building materials price list | نشرة أسعار مواد البناء";
            this.mnuEG_BuildingMaterialsPriceList.Name = "mnuEG_BuildingMaterialsPriceList";
            this.mnuEG_BuildingMaterialsPriceList.ShowImage = true;
            this.mnuEG_BuildingMaterialsPriceList.ItemsLoading += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.mnuDynamic_ItemsLoading);
            // 
            // mnuEG_BusinessDirectory
            // 
            this.mnuEG_BusinessDirectory.ControlSize = Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;
            this.mnuEG_BusinessDirectory.Dynamic = true;
            this.mnuEG_BusinessDirectory.Label = "Business Directory | دليل الشركات";
            this.mnuEG_BusinessDirectory.Name = "mnuEG_BusinessDirectory";
            this.mnuEG_BusinessDirectory.ShowImage = true;
            this.mnuEG_BusinessDirectory.ItemsLoading += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.mnuDynamic_ItemsLoading);
            // 
            // grpEG_CompensationRates
            // 
            this.grpEG_CompensationRates.Items.Add(this.mnuEG_CompensationRates);
            this.grpEG_CompensationRates.Label = "Compensation Rates";
            this.grpEG_CompensationRates.Name = "grpEG_CompensationRates";
            // 
            // mnuEG_CompensationRates
            // 
            this.mnuEG_CompensationRates.ControlSize = Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;
            this.mnuEG_CompensationRates.Dynamic = true;
            this.mnuEG_CompensationRates.Label = "تعويضات عقود المقاولات والتوريدات والخدمات العامة";
            this.mnuEG_CompensationRates.Name = "mnuEG_CompensationRates";
            this.mnuEG_CompensationRates.ShowImage = true;
            this.mnuEG_CompensationRates.ItemsLoading += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.mnuDynamic_ItemsLoading);
            // 
            // tabEgypt
            // 
            this.tabEgypt.Groups.Add(this.group11);
            this.tabEgypt.Groups.Add(this.grpEG_Housing);
            this.tabEgypt.Groups.Add(this.grpEG_CompensationRates);
            this.tabEgypt.Label = "Egypt";
            this.tabEgypt.Name = "tabEgypt";
            this.tabEgypt.Position = this.Factory.RibbonPosition.BeforeOfficeId("TabInsert");
            this.tabEgypt.Visible = false;
            // 
            // tabGCC
            // 
            this.tabGCC.Groups.Add(this.grpSaudiArabia);
            this.tabGCC.Groups.Add(this.grpUnitedArabEmirates);
            this.tabGCC.Groups.Add(this.grpKuwait);
            this.tabGCC.Groups.Add(this.grpQatar);
            this.tabGCC.Groups.Add(this.grpBahrain);
            this.tabGCC.Groups.Add(this.grpOman);
            this.tabGCC.Label = "GCC";
            this.tabGCC.Name = "tabGCC";
            this.tabGCC.Position = this.Factory.RibbonPosition.BeforeOfficeId("TabInsert");
            this.tabGCC.Visible = false;
            // 
            // mbiXRibbon
            // 
            this.Name = "mbiXRibbon";
            this.RibbonType = "Microsoft.Excel.Workbook";
            this.Tabs.Add(this.tabRateX);
            this.Tabs.Add(this.tabRepository);
            this.Tabs.Add(this.tabModule);
            this.Tabs.Add(this.tabEgypt);
            this.Tabs.Add(this.tabGCC);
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
            this.grpNotifications.ResumeLayout(false);
            this.grpNotifications.PerformLayout();
            this.grpConsole.ResumeLayout(false);
            this.grpConsole.PerformLayout();
            this.tabRepository.ResumeLayout(false);
            this.tabRepository.PerformLayout();
            this.group8.ResumeLayout(false);
            this.group8.PerformLayout();
            this.grpCodesLibrary.ResumeLayout(false);
            this.grpCodesLibrary.PerformLayout();
            this.tabModule.ResumeLayout(false);
            this.tabModule.PerformLayout();
            this.grpStationX.ResumeLayout(false);
            this.grpStationX.PerformLayout();
            this.grpRebarX.ResumeLayout(false);
            this.grpRebarX.PerformLayout();
            this.group11.ResumeLayout(false);
            this.group11.PerformLayout();
            this.grpSaudiArabia.ResumeLayout(false);
            this.grpSaudiArabia.PerformLayout();
            this.grpUnitedArabEmirates.ResumeLayout(false);
            this.grpUnitedArabEmirates.PerformLayout();
            this.grpKuwait.ResumeLayout(false);
            this.grpKuwait.PerformLayout();
            this.grpQatar.ResumeLayout(false);
            this.grpQatar.PerformLayout();
            this.grpBahrain.ResumeLayout(false);
            this.grpBahrain.PerformLayout();
            this.grpOman.ResumeLayout(false);
            this.grpOman.PerformLayout();
            this.grpEG_Housing.ResumeLayout(false);
            this.grpEG_Housing.PerformLayout();
            this.grpEG_CompensationRates.ResumeLayout(false);
            this.grpEG_CompensationRates.PerformLayout();
            this.tabEgypt.ResumeLayout(false);
            this.tabEgypt.PerformLayout();
            this.tabGCC.ResumeLayout(false);
            this.tabGCC.PerformLayout();
            this.grpFirstRunSetup.ResumeLayout(false);
            this.grpFirstRunSetup.PerformLayout();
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
        internal Microsoft.Office.Tools.Ribbon.RibbonGroup grpNotifications;
        internal Microsoft.Office.Tools.Ribbon.RibbonGroup grpConsole;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton btnETLinspector;
        internal Microsoft.Office.Tools.Ribbon.RibbonMenu mnuExport;
        internal Microsoft.Office.Tools.Ribbon.RibbonGroup group5;
        internal Microsoft.Office.Tools.Ribbon.RibbonSplitButton splitDiesel;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton splitDieselView1;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton splitDieselView2;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton splitDieselView3;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton splitDieselView4;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton splitDieselView5;
        internal Microsoft.Office.Tools.Ribbon.RibbonSplitButton splitFuel;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton splitFuelView1;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton splitFuelView2;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton splitFuelView3;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton splitFuelView4;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton splitFuelView5;
        internal Microsoft.Office.Tools.Ribbon.RibbonSeparator splitFuelSeparator1;
        internal Microsoft.Office.Tools.Ribbon.RibbonSeparator splitFuelSeparator2;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton btnLiquidBitumen;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton btnDataExplorer;
        internal Microsoft.Office.Tools.Ribbon.RibbonGroup group6;
        internal Microsoft.Office.Tools.Ribbon.RibbonToggleButton tglShowTabRepository;
        internal Microsoft.Office.Tools.Ribbon.RibbonTab tabRepository;
        internal Microsoft.Office.Tools.Ribbon.RibbonToggleButton tglShowTabModule;
        internal Microsoft.Office.Tools.Ribbon.RibbonTab tabModule;
        internal Microsoft.Office.Tools.Ribbon.RibbonGroup grpStationX;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton btnStationX;
        internal Microsoft.Office.Tools.Ribbon.RibbonGroup grpRebarX;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton btnRebarX;
        internal Microsoft.Office.Tools.Ribbon.RibbonGroup grpCodesLibrary;
        internal Microsoft.Office.Tools.Ribbon.RibbonMenu mnuEurocode;
        internal Microsoft.Office.Tools.Ribbon.RibbonMenu mnuAashto;
        internal Microsoft.Office.Tools.Ribbon.RibbonMenu mnuSbc;
        internal Microsoft.Office.Tools.Ribbon.RibbonMenu mnuShc;
        internal Microsoft.Office.Tools.Ribbon.RibbonMenu mnuScd;
        internal Microsoft.Office.Tools.Ribbon.RibbonMenu mnuRics;
        internal Microsoft.Office.Tools.Ribbon.RibbonMenu mnuGuides;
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
        internal Microsoft.Office.Tools.Ribbon.RibbonButton btnSyncAssets;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton btnLog;
        internal Microsoft.Office.Tools.Ribbon.RibbonMenu mnuNotifications;
        internal Microsoft.Office.Tools.Ribbon.RibbonGroup group7;
        internal Microsoft.Office.Tools.Ribbon.RibbonGroup group10;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton btnLinkedin;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton btnGithub;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton btnWebsite;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton btnWebWindow;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton btnEmail;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton btnWhatsapp;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton btnYouTube;
        internal Microsoft.Office.Tools.Ribbon.RibbonGroup group11;
        internal Microsoft.Office.Tools.Ribbon.RibbonMenu mnuEgypt;
        internal Microsoft.Office.Tools.Ribbon.RibbonGroup grpSaudiArabia;
        internal Microsoft.Office.Tools.Ribbon.RibbonGroup grpUnitedArabEmirates;
        internal Microsoft.Office.Tools.Ribbon.RibbonGroup grpKuwait;
        internal Microsoft.Office.Tools.Ribbon.RibbonGroup grpQatar;
        internal Microsoft.Office.Tools.Ribbon.RibbonGroup grpBahrain;
        internal Microsoft.Office.Tools.Ribbon.RibbonGroup grpOman;
        internal Microsoft.Office.Tools.Ribbon.RibbonMenu mnuSaudiArabia;
        internal Microsoft.Office.Tools.Ribbon.RibbonSeparator sepSA_1;
        internal Microsoft.Office.Tools.Ribbon.RibbonMenu mnuSA_BuildingMaterialsPriceList;
        internal Microsoft.Office.Tools.Ribbon.RibbonMenu mnuUnitedArabEmirates;
        internal Microsoft.Office.Tools.Ribbon.RibbonMenu mnuKuwait;
        internal Microsoft.Office.Tools.Ribbon.RibbonMenu mnuQatar;
        internal Microsoft.Office.Tools.Ribbon.RibbonMenu mnuBahrain;
        internal Microsoft.Office.Tools.Ribbon.RibbonMenu mnuOman;
        internal Microsoft.Office.Tools.Ribbon.RibbonGroup grpEG_Housing;
        internal Microsoft.Office.Tools.Ribbon.RibbonGroup grpEG_CompensationRates;
        internal Microsoft.Office.Tools.Ribbon.RibbonMenu mnuEG_CompensationRates;
        internal Microsoft.Office.Tools.Ribbon.RibbonMenu mnuEG_BuildingMaterialsPriceList;
        internal Microsoft.Office.Tools.Ribbon.RibbonMenu mnuEG_BusinessDirectory;
        internal Microsoft.Office.Tools.Ribbon.RibbonTab tabEgypt;
        internal Microsoft.Office.Tools.Ribbon.RibbonTab tabGCC;
        internal Microsoft.Office.Tools.Ribbon.RibbonGroup grpFirstRunSetup;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton btnFirstRunSetup;
        internal Microsoft.Office.Tools.Ribbon.RibbonLabel lblFirstRunSetupStatus;
        internal Microsoft.Office.Tools.Ribbon.RibbonLabel lblFirstRunSetupDetail;
    }

    partial class ThisRibbonCollection
    {
        internal mbiXRibbon mbiXRibbon
        {
            get { return this.GetRibbon<mbiXRibbon>(); }
        }
    }
}