using System.Collections.Generic;
namespace mbi.platform.drawing.pdf { public interface IPaperPage {
  void MoveTo(double x, double y);
  void LineTo(double x, double y);
  void CurveTo(double x1, double y1, double x2, double y2, double x3, double y3);
  void ClosePath();
  void Rectangle(double x, double y, double width, double height);
  void Stroke();
  void Fill();
  void FillEvenOdd();
  void ClipEvenOdd();
  void Save();
  void Restore();
  void LineWidth(double mm);
  void Dash(IReadOnlyList<double> mm, double phase);
  void SolidLine();
  void ButtCaps();
  void RoundCaps();
  void StrokeGray(double level);
  void FillGray(double level);
  void FillAlpha(double alpha);
  void ShowText(double x, double y, double sizeMm, double angle, string text);
  void Shape(EntityRef entity, string role);
} }
