using System; using System.Collections.Generic; using System.Globalization; using System.Linq; using System.Text; using mbi.platform; using mbi.platform.drawing; using mbi.platform.drawing.pdf;
internal sealed class SvgPage : IPaperPage {
 struct S { public double W, A; public string D, G, F; public bool Butt; public int Open; }
 readonly double H, K; readonly FontSubset sub; public readonly StringBuilder O=new StringBuilder(), P=new StringBuilder(); readonly Stack<S> st=new Stack<S>(); S s=new S{A=1,D="",G="0",F="0"}; string ent=""; int clip; public int N0;
 public SvgPage(double w,double h,FontSubset f){H=h;sub=f;O.Append("<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 "+N(w)+" "+N(h)+"\" stroke-linejoin=\"round\" stroke-linecap=\"round\" fill=\"none\" font-family=\"Segoe UI\" style=\"font-kerning:none\">");}
 static string N(double v){ var t=Math.Round(v,3).ToString("0.###",CultureInfo.InvariantCulture); return t=="-0"?"0":t; }
 static string C(string g){ int v=(int)Math.Round(double.Parse(g,CultureInfo.InvariantCulture)*255); return "rgb("+v+","+v+","+v+")"; }
 string Y(double y)=>N(H-y);
 public void MoveTo(double x,double y)=>P.Append("M"+N(x)+" "+Y(y)); public void LineTo(double x,double y)=>P.Append("L"+N(x)+" "+Y(y));
 public void CurveTo(double a,double b,double c,double d,double e,double f)=>P.Append("C"+N(a)+" "+Y(b)+" "+N(c)+" "+Y(d)+" "+N(e)+" "+Y(f)); public void ClosePath()=>P.Append("Z");
 public void Rectangle(double x,double y,double w,double h)=>P.Append("M"+N(x)+" "+Y(y)+"h"+N(w)+"v"+N(-h)+"h"+N(-w)+"Z");
 void End(string a){ O.Append("<path"+ent+a+" d=\""+P+"\"/>"); P.Clear(); N0++; }
 public void Stroke()=>End(" stroke=\""+C(s.G)+"\" stroke-width=\""+N(s.W)+"\""+s.D+(s.Butt?" stroke-linecap=\"butt\"":"")); string F0=>" fill=\""+C(s.F)+"\""+(s.A==1?"":" fill-opacity=\""+N(s.A)+"\"");
 public void Fill()=>End(F0); public void FillEvenOdd()=>End(F0+" fill-rule=\"evenodd\"");
 public void ClipEvenOdd(){ clip++; O.Append("<clipPath id=\"c"+clip+"\"><path d=\""+P+"\"/></clipPath><g clip-path=\"url(#c"+clip+")\">"); P.Clear(); s.Open++; }
 public void Save(){ st.Push(s); s.Open=0; } public void Restore(){ for(int i=0;i<s.Open;i++) O.Append("</g>"); s=st.Pop(); }
 public void LineWidth(double mm){s.W=mm;} public void Dash(IReadOnlyList<double> mm,double ph){s.D=" stroke-dasharray=\""+string.Join(" ",mm.Select(N))+"\"";} public void SolidLine(){s.D="";} public void ButtCaps(){s.Butt=true;} public void RoundCaps(){s.Butt=false;}
 public void StrokeGray(double g){s.G=g.ToString(CultureInfo.InvariantCulture);} public void FillGray(double g){s.F=g.ToString(CultureInfo.InvariantCulture);} public void FillAlpha(double a){s.A=a;}
 public void Shape(EntityRef e,string role){ ent=" data-role=\""+role+"\""+(e.IsEmpty?"":" data-entity=\""+System.Security.SecurityElement.Escape(e.ToString())+"\""); }
 public void ShowText(double x,double y,double em,double a,string t){ double w=0; foreach(char c in t) if(sub.GlyphOf.TryGetValue(c,out int g)) w+=sub.Width(g); N0++;
  O.Append("<text"+ent+F0+" font-size=\""+N(em)+"\" textLength=\""+N(w*em/1000)+"\" x=\""+N(x)+"\" y=\""+Y(y)+"\""+(a==0?"":" transform=\"rotate("+N(-a*180/Math.PI)+" "+N(x)+" "+Y(y)+")\"")+">"+System.Security.SecurityElement.Escape(t)+"</text>"); }
 public string Done()=>O+"</svg>"; }
