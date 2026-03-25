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
            this.tab1 = this.Factory.CreateRibbonTab();
            this.group1 = this.Factory.CreateRibbonGroup();
            this.btnSubscription = this.Factory.CreateRibbonButton();
            this.splitbtnData = this.Factory.CreateRibbonSplitButton();
            this.btnUserGuide = this.Factory.CreateRibbonButton();
            this.group2 = this.Factory.CreateRibbonGroup();
            this.btnCheckUpdates = this.Factory.CreateRibbonButton();
            this.btnSyncIcons = this.Factory.CreateRibbonButton();
            this.btnControlPanel = this.Factory.CreateRibbonButton();
            this.group3 = this.Factory.CreateRibbonGroup();
            this.button1 = this.Factory.CreateRibbonButton();
            this.button2 = this.Factory.CreateRibbonButton();
            this.btnETLinspector = this.Factory.CreateRibbonButton();
            this.group4 = this.Factory.CreateRibbonGroup();
            this.btnRedundancy = this.Factory.CreateRibbonButton();
            this.tab1.SuspendLayout();
            this.group1.SuspendLayout();
            this.group2.SuspendLayout();
            this.group3.SuspendLayout();
            this.group4.SuspendLayout();
            this.SuspendLayout();
            // 
            // tab1
            // 
            this.tab1.Groups.Add(this.group1);
            this.tab1.Groups.Add(this.group2);
            this.tab1.Groups.Add(this.group3);
            this.tab1.Groups.Add(this.group4);
            this.tab1.Label = "RateX";
            this.tab1.Name = "tab1";
            // 
            // group1
            // 
            this.group1.Items.Add(this.btnSubscription);
            this.group1.Items.Add(this.splitbtnData);
            this.group1.Items.Add(this.btnUserGuide);
            this.group1.Label = "User Profile";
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
            // btnUserGuide
            // 
            this.btnUserGuide.Label = "User Guide";
            this.btnUserGuide.Name = "btnUserGuide";
            this.btnUserGuide.Click += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.btnUserGuide_Click);
            // 
            // group2
            // 
            this.group2.Items.Add(this.btnCheckUpdates);
            this.group2.Items.Add(this.btnSyncIcons);
            this.group2.Items.Add(this.btnControlPanel);
            this.group2.Label = "group2";
            this.group2.Name = "group2";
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
            // btnControlPanel
            // 
            this.btnControlPanel.Label = "Control Panel";
            this.btnControlPanel.Name = "btnControlPanel";
            this.btnControlPanel.Click += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.btnControlPanel_Click);
            // 
            // group3
            // 
            this.group3.Items.Add(this.button1);
            this.group3.Items.Add(this.button2);
            this.group3.Items.Add(this.btnETLinspector);
            this.group3.Label = "group3";
            this.group3.Name = "group3";
            // 
            // button1
            // 
            this.button1.Label = "button1";
            this.button1.Name = "button1";
            // 
            // button2
            // 
            this.button2.Label = "button2";
            this.button2.Name = "button2";
            // 
            // btnETLinspector
            // 
            this.btnETLinspector.Label = "ETL inspector";
            this.btnETLinspector.Name = "btnETLinspector";
            this.btnETLinspector.Click += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.btnETLinspector_Click);
            // 
            // group4
            // 
            this.group4.Items.Add(this.btnRedundancy);
            this.group4.Label = "group4";
            this.group4.Name = "group4";
            // 
            // btnRedundancy
            // 
            this.btnRedundancy.Label = "Redundancy";
            this.btnRedundancy.Name = "btnRedundancy";
            this.btnRedundancy.Click += new Microsoft.Office.Tools.Ribbon.RibbonControlEventHandler(this.btnRedundancy_Click);
            // 
            // mbiXRibbon
            // 
            this.Name = "mbiXRibbon";
            this.RibbonType = "Microsoft.Excel.Workbook";
            this.Tabs.Add(this.tab1);
            this.Load += new Microsoft.Office.Tools.Ribbon.RibbonUIEventHandler(this.mbiXRibbon_Load);
            this.tab1.ResumeLayout(false);
            this.tab1.PerformLayout();
            this.group1.ResumeLayout(false);
            this.group1.PerformLayout();
            this.group2.ResumeLayout(false);
            this.group2.PerformLayout();
            this.group3.ResumeLayout(false);
            this.group3.PerformLayout();
            this.group4.ResumeLayout(false);
            this.group4.PerformLayout();
            this.ResumeLayout(false);

        }

        #endregion

        internal Microsoft.Office.Tools.Ribbon.RibbonTab tab1;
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
        internal Microsoft.Office.Tools.Ribbon.RibbonGroup group4;
        internal Microsoft.Office.Tools.Ribbon.RibbonButton btnRedundancy;
    }

    partial class ThisRibbonCollection
    {        internal mbiXRibbon mbiXRibbon
        {
            get { return this.GetRibbon<mbiXRibbon>(); }
        }
    }
}
