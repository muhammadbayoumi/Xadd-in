using System;
using System.Collections.Generic;

namespace mbiXaddin.Features.Redundancy
{
    // ═══════════════════════════════════════════════════════════
    //  Enums
    // ═══════════════════════════════════════════════════════════

    public enum RelType : byte { FS = 0, SS = 1, FF = 2, SF = 3 }

    public enum DeleteVerdict : byte
    {
        Keep = 0,
        DeleteSamePair = 1,   // Phase 1
        DeleteTransitive = 2, // Phase 2
        Review = 3            // Phase 3 — calendar mismatch on path
    }

    // ═══════════════════════════════════════════════════════════
    //  Compact structs — cache-friendly for 250K+ edges
    // ═══════════════════════════════════════════════════════════

    /// <summary>
    /// Represents one relationship row from P6.
    /// Indexed by its position in the flat array (== Excel row order).
    /// </summary>
    public struct Relation
    {
        public int PredIdx;      // index into ActivityMap
        public int SuccIdx;      // index into ActivityMap
        public RelType Type;
        public double LagDays;
        public int ExcelRow;     // 1-based row in TASKPRED sheet
        public DeleteVerdict Verdict;

        /// <summary>
        /// Effective weight W in the canonical form: Succ.ES ≥ Pred.ES + W
        /// </summary>
        public double EffectiveWeight;

        public int ConflictingActivityIdx; // <--- السطر الجديد لحفظ النشاط المتعارض
        public string ReasonText; // <--- السطر الجديد لحفظ سبب الحذف والعلاقة الأساسية
    }

    /// <summary>
    /// Minimal activity data needed by the engine.
    /// </summary>
    public struct ActivityInfo
    {
        public int Index;            // sequential 0-based index
        public string Id;            // <--- تمت إضافة هذا السطر لحفظ كود النشاط (Task Code)
        public double DurationDays;
        public int CalendarIdx;      // index into a small calendar list (0,1,2...)
    }

    /// <summary>
    /// One outgoing edge in the adjacency list.
    /// </summary>
    public struct Edge
    {
        public int Target;           // node index
        public double Weight;        // effective weight
        public int RelationIdx;      // index into Relation[] array
    }

    // ═══════════════════════════════════════════════════════════
    //  Column mapping (auto-detected from headers)
    // ═══════════════════════════════════════════════════════════

    public sealed class SheetColumnMap
    {
        // TASK sheet
        public int TaskCode = -1;
        public int Duration = -1;
        public int CalendarId = -1;

        // TASKPRED sheet
        public int PredId = -1;
        public int SuccId = -1;
        public int PredType = -1;
        public int Lag = -1;
        public int DeleteFlag = -1;

        public bool IsTaskValid => TaskCode >= 0 && Duration >= 0 && CalendarId >= 0;
        public bool IsPredValid => PredId >= 0 && SuccId >= 0 && PredType >= 0
                                 && Lag >= 0 && DeleteFlag >= 0;
    }

    // ═══════════════════════════════════════════════════════════
    //  Progress & Results
    // ═══════════════════════════════════════════════════════════

    public sealed class RedundancyProgress
    {
        public string Phase { get; set; }
        public string Message { get; set; }
        public int Percent { get; set; }
    }

    public class RedundancyResult
    {
        public int TotalRelations { get; set; }
        public int TotalActivities { get; set; }
        public int SamePairDeleted { get; set; }
        public int TransitiveDeleted { get; set; }
        public int CalendarReview { get; set; }
        public TimeSpan Elapsed { get; set; }
        public bool HasCycle { get; set; }
        public List<string> CycleActivities { get; set; }

        // أضف هذا السطر لكي يستقبل القائمة الجديدة الخاصة بالـ Loops
        public List<List<string>> AllLoops { get; set; }

        public int Kept => TotalRelations - (SamePairDeleted + TransitiveDeleted);
        public string Summary => $"Analysis completed in {Elapsed.TotalSeconds:F1}s. " +
                                 $"Checked {TotalRelations} relations. Flagged {SamePairDeleted + TransitiveDeleted} redundant.";
    }
}