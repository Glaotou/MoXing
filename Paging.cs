using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using System.Windows.Media.Imaging;

public enum TurnMode { 按行, 整页, 像素位移, 擦除 }

partial class Strip
{
    double pixelOffset;
    readonly List<int> rowOffsets=new List<int>();
    int pageDistance;
    string appliedLayoutSignature;
    RenderTargetBitmap wipeOldPage;
    long wipeStartedAt;
    int wipeDurationMs=1;
    bool wipeInteractive;
    double wipeManualProgress;
    bool suppressRepaint;
    int AvailableTextHeight
    {
        get { return Math.Max(1, Screen.FromControl(this).WorkingArea.Height - marginTop - marginBottom - padTop - padBottom); }
    }
    int TextHeight
    {
        get
        {
            int available=AvailableTextHeight;
            if(opt.阅读高度>0)return Math.Min(opt.阅读高度,available);
            int rowsHigh = opt.多行模式 ? opt.显示行数 : 1;
            if(IsHorizontalScroll)return Math.Min(MinimumReadingHeight,available);
            if (opt.翻页方式 == TurnMode.像素位移){
                long requested=(long)Step*rowsHigh+Clamp(opt.末行可见像素,0,Step-1);
                return (int)Math.Min(available,Math.Max(MinimumReadingHeight,requested));
            }
            return Math.Min(available,Math.Max(MinimumReadingHeight,Step*Math.Max(1,Math.Min(rowsHigh,available/Step))));
        }
    }
    bool HasHeaderContent { get { return opt.显示页眉&&(!String.IsNullOrEmpty(opt.页眉左)||!String.IsNullOrEmpty(opt.页眉中)||!String.IsNullOrEmpty(opt.页眉右)); } }
    bool HasFooterContent { get { return opt.显示页脚&&(!String.IsNullOrEmpty(opt.页脚左)||!String.IsNullOrEmpty(opt.页脚中)||!String.IsNullOrEmpty(opt.页脚右)); } }
    int HeaderBand { get { return HasHeaderContent ? Math.Max(20,Font.Height) : 0; } }
    int FooterBand { get { return HasFooterContent ? Math.Max(20,Font.Height) : 0; } }
    int BodyTextHeight { get { return Math.Max(1,TextHeight-HeaderBand-FooterBand); } }
    int ParagraphAdvance { get { return (int)Math.Min(Int32.MaxValue,Math.Max(1,Math.Round(Step+opt.段矩))); } }
    int PageRows { get { return Math.Max(1, BodyTextHeight / Step); } }
    bool ActiveScrollMode { get { return timer.Enabled?opt.自动翻页方式==TurnMode.像素位移:opt.翻页方式==TurnMode.像素位移; } }
    bool IsHorizontalScroll { get { return ActiveScrollMode&&!opt.多行模式; } }
    int HorizontalScrollDistance { get { return Math.Max(1,ContentWidth-10-Gutter); } }
    bool IsParagraphStart(int p){return !opt.不留空行&&p>=0&&p<body.Length&&p==starts[RowNo(p)];}
    int AdvanceToRow(int next){return next<body.Length&&IsParagraphStart(next)?ParagraphAdvance:Step;}
    void ResetHistoryIfLayoutChanged(int width){
        string signature=bodyVersion+"|"+width+"|"+Font.ToString()+"|"+opt.字矩+"|"+opt.段矩+"|"+opt.字重+"|"+opt.字体文件+"|"+opt.自动换行+"|"+opt.不留空行+"|"+opt.首行缩进+"|"+opt.多行模式;
        if(signature==appliedLayoutSignature)return;
        appliedLayoutSignature=signature;
        history.Clear();
    }

    // All navigation uses the same physical-line and wrapped-line boundaries as drawing.
    int LayoutRow(int p, bool draw)
    {
        if(opt.不留空行)return LayoutContinuousRow(p,draw);
        int j = RowNo(p) + 1;
        int limit = j < starts.Count ? starts[j] - 1 : body.Length;
        int start = p;
        if (p == starts[j - 1])
            while (start < limit && char.IsWhiteSpace(body[start])) start++;
        int q = start == limit ? start : Fit(start, limit);
        if (draw)
        {
            rowIds.Add(rows.Count == 0 || p == starts[j - 1] ? j - 1 : -1);
            rows.Add((p == starts[j - 1] ? new string((char)0x3000,Math.Max(0,Math.Min(5,opt.首行缩进))) : "") + body.Substring(start, q - start));
        }
        int next = opt.自动换行 ? q : limit;
        return next < body.Length && body[next] == '\n' ? next + 1 : next;
    }

    // Keep source offsets for bookmarks/search; only the displayed row joins paragraphs.
    int LayoutContinuousRow(int p,bool draw)
    {
        var text=new System.Text.StringBuilder();var source=new List<int>();
        bool leading=p==0||(p>0&&body[p-1]=='\n');int cursor=p;
        int capacity=Math.Max(2,ContentWidth+2);
        while(cursor<body.Length&&(text.Length<capacity||char.IsHighSurrogate(body[cursor-1]))){
            char c=body[cursor];
            if(c=='\r'||c=='\n'){leading=true;cursor++;continue;}
            if(leading&&char.IsWhiteSpace(c)){cursor++;continue;}
            leading=false;source.Add(cursor);text.Append(c);cursor++;
        }
        string part=text.ToString();int count=FitText(part,0,part.Length);
        if(draw){rows.Add(part.Substring(0,count));rowIds.Add(rows.Count==1?RowNo(p):-1);}
        return count<source.Count?source[count]:cursor;
    }
    bool AtParagraphIndent(int p)
    {
        if(p<=0)return true;
        int scan=p-1;
        while(scan>=0&&(body[scan]=='\r'||body[scan]=='\n'||char.IsWhiteSpace(body[scan]))){
            if(body[scan]=='\n'||body[scan]=='\r')return true;
            scan--;
        }
        return scan<0;
    }
    static bool CombiningContinuation(char c)
    {
        System.Globalization.UnicodeCategory category=CharUnicodeInfo.GetUnicodeCategory(c);
        return category==System.Globalization.UnicodeCategory.NonSpacingMark||
            category==System.Globalization.UnicodeCategory.SpacingCombiningMark||
            category==System.Globalization.UnicodeCategory.EnclosingMark;
    }
    // Find the previous displayed row from the current position only. This avoids
    // laying out the entire book from offset 0 before the first upward wheel/page turn.
    int PreviousFittingRowStart(int from)
    {
        if(from<=0)return 0;
        int stop=from;
        if(stop>0&&body[stop-1]=='\n')stop--;
        int paragraphStart=0;
        if(!opt.不留空行){
            if(stop<=0)return 0;
            paragraphStart=body.LastIndexOf('\n',stop-1)+1;
            if(!opt.自动换行)return paragraphStart;
        }
        int span=256;
        while(true){
            int start=opt.不留空行?Math.Max(0,stop-span):paragraphStart;
            while(start>0&&start<stop&&(char.IsLowSurrogate(body[start])||CombiningContinuation(body[start])))start--;
            var visible=new System.Text.StringBuilder();
            var source=new List<int>();
            bool leading=opt.不留空行?AtParagraphIndent(start):true;
            for(int cursor=start;cursor<stop;cursor++){
                char c=body[cursor];
                if(c=='\r'||c=='\n'){leading=true;continue;}
                if(leading&&char.IsWhiteSpace(c))continue;
                leading=false;visible.Append(c);source.Add(cursor);
            }
            if(visible.Length==0)return start==0?0:(opt.不留空行?Math.Max(0,stop-span):paragraphStart);
            string text=visible.ToString();int[] units=StringInfo.ParseCombiningCharacters(text);
            Func<int,bool> fits=delegate(int drop){
                int at=drop==units.Length?text.Length:units[drop];
                return LineWidth(text.Substring(at))<=ContentWidth-10-Gutter;
            };
            if(!fits(units.Length-1))return source[units[units.Length-1]];
            if(fits(0)){
                if(opt.不留空行&&start>0){span*=2;continue;}
                return opt.不留空行?start:paragraphStart;
            }
            int low=1,high=units.Length-1;
            while(low<high){
                int mid=(low+high)/2;
                if(fits(mid))high=mid;else low=mid+1;
            }
            int textIndex=units[low];
            int result=source[textIndex];
            return result<=0&&opt.不留空行?0:result;
        }
    }

    void Render()
    {
        LayoutPage();
        if (reading) Speak();
    }

    void LayoutPage()
    {
        rows.Clear();
        rowIds.Clear();
        rowOffsets.Clear();
        if (!ActiveScrollMode) pixelOffset = 0;
        if(IsHorizontalScroll){
            if(opt.末行可见像素!=0)opt.末行可见像素=0;
            pixelOffset=Math.Max(0,Math.Min(pixelOffset,HorizontalScrollDistance-0.001));
            int hp=pos;
            for(int i=0;i<2&&hp<body.Length;i++){
                hp=LayoutRow(hp,true);rowOffsets.Add(i*Step);
                if(i==0){end=hp;pageEnd=hp;}
            }
            if(end>=body.Length)pixelOffset=0;
            pageDistance=HorizontalScrollDistance;
            line=rows.FirstOrDefault()??"";
            Repaint();return;
        }
        if (ActiveScrollMode)
            pixelOffset = Math.Max(0, Math.Min(pixelOffset, AdvanceToRow(LayoutRow(pos, false)) - 0.001));
        int p = pos, height = BodyTextHeight, fullRows = 0, rowTop = 0;
        pageEnd = end = pos;
        for (int i = 0; p < body.Length; i++)
        {
            if (i > 0) rowTop += IsParagraphStart(p) ? ParagraphAdvance : Step;
            if (rowTop - pixelOffset >= height) break;
            p = LayoutRow(p, true);
            rowOffsets.Add(rowTop);
            if (i == 0) end = p;
            if (rowTop + Step <= height) { fullRows = i + 1; pageEnd = p; }
        }
        if (rows.Count > fullRows) pageDistance = rowOffsets[fullRows];
        else
        {
            int last = Math.Max(0, rows.Count - 1);
            pageDistance = rowOffsets.Count == 0 ? Step : rowOffsets[last] + AdvanceToRow(p);
        }
        if (end >= body.Length) pixelOffset = 0;
        line = rows.FirstOrDefault() ?? "";
        Repaint();
    }

    void SetPosition(int p, double offset)
    {
        history.Clear();
        pos = Math.Max(0, Math.Min(body.Length - 1, p));
        if (pos > 0 && char.IsLowSurrogate(body[pos])) pos--;
        pixelOffset = offset;
        Render();
    }

    void Jump(int p) { SetPosition(p, 0); }
    void MoveUp() { Turn(-1); }
    void MoveDown() { Turn(1); }
    void MoveLeft() { Turn(-1); }
    void MoveRight() { Turn(1); }
    // Narration advances one spoken row at a time.
    void Next() { ScrollByPixels(Step); }
    void Prev() { ScrollByPixels(-Step); }

    void Turn(int direction)
    {
        if(opt.翻页方式==TurnMode.擦除){ManualWipeTurn(direction);return;}
        CancelPageWipe();
        double distance;
        switch (opt.翻页方式)
        {
            case TurnMode.按行: distance = (double)Step * opt.每次翻行数; break;
            case TurnMode.像素位移: distance = opt.每次位移; break;
            default:
                if (direction > 0 && pageEnd >= body.Length) { Finish(); return; }
                distance = direction < 0 ? BackwardPageDistance() : (pageDistance > 0 ? pageDistance : Step * PageRows);
                break;
        }
        ScrollByPixels(direction * distance);
    }

    void MoveFullPage(int direction)
    {
        if(direction>0&&pageEnd>=body.Length){Finish();return;}
        double distance=direction<0?BackwardPageDistance():(pageDistance>0?pageDistance:Step*PageRows);
        ScrollByPixels(direction*distance);
    }

    void StartWipeTurn(int direction,int durationMs)
    {
        CancelPageWipe();
        if(durationMs<=30){MoveFullPage(direction);return;}
        RenderTargetBitmap previous=PaintPage(Width,Height);
        int oldPos=pos;
        suppressRepaint=true;try{MoveFullPage(direction);}finally{suppressRepaint=false;}
        if(pos==oldPos||IsDisposed||!Visible)return;
        wipeOldPage=previous;wipeInteractive=false;wipeManualProgress=0;wipeDurationMs=Math.Max(1,durationMs);wipeStartedAt=Stopwatch.GetTimestamp();
        wipeTimer.Start();Repaint();
    }

    void ManualWipeTurn(int direction)
    {
        if(wipeOldPage!=null&&wipeInteractive)
        {
            wipeManualProgress=Math.Max(0,Math.Min(1,wipeManualProgress+direction*0.1));
            if(wipeManualProgress>=1){CancelPageWipe();Repaint();}else Repaint();
            return;
        }
        CancelPageWipe();
        RenderTargetBitmap previous=PaintPage(Width,Height);
        int oldPos=pos;
        suppressRepaint=true;try{MoveFullPage(direction);}finally{suppressRepaint=false;}
        if(pos==oldPos||IsDisposed||!Visible)return;
        wipeOldPage=previous;wipeInteractive=true;wipeManualProgress=0;Repaint();
    }

    void CancelPageWipe(){wipeOldPage=null;wipeInteractive=false;wipeManualProgress=0;if(wipeTimer!=null)wipeTimer.Stop();}
    double WipeProgress()
    {
        if(wipeOldPage==null)return 1;
        if(wipeInteractive)return Math.Max(0,Math.Min(1,wipeManualProgress));
        double elapsed=(Stopwatch.GetTimestamp()-wipeStartedAt)*1000.0/Stopwatch.Frequency;
        return Math.Max(0,Math.Min(1,elapsed/Math.Max(1,wipeDurationMs)));
    }
    bool WipeHorizontal { get { return PageRows<=1; } }
    bool WipeLineHit(System.Drawing.Point point)
    {
        if(wipeOldPage==null||!wipeInteractive)return false;
        int mt=Math.Max(0,marginTop),ml=Math.Max(0,marginLeft),bodyTop=mt+padTop+HeaderBand,bodyH=BodyTextHeight,left=ml+padLeft,right=left+ContentWidth;
        if(WipeHorizontal){
            double lineX=left+ContentWidth*WipeProgress();
            return point.Y>=bodyTop&&point.Y<=bodyTop+bodyH&&Math.Abs(point.X-lineX)<=15;
        }
        double lineY=bodyTop+bodyH*WipeProgress();
        return point.X>=left&&point.X<=right&&Math.Abs(point.Y-lineY)<=15;
    }
    void DragWipeLine(System.Drawing.Point point)
    {
        if(wipeOldPage==null||!wipeInteractive)return;
        int mt=Math.Max(0,marginTop),ml=Math.Max(0,marginLeft),bodyTop=mt+padTop+HeaderBand,bodyH=Math.Max(1,BodyTextHeight);
        if(WipeHorizontal){int left=ml+padLeft;wipeManualProgress=Math.Max(0,Math.Min(1,(point.X-left)/(double)Math.Max(1,ContentWidth)));}
        else wipeManualProgress=Math.Max(0,Math.Min(1,(point.Y-bodyTop)/(double)bodyH));
        Repaint();
    }
    void FinishWipeDrag()
    {
        if(wipeOldPage!=null&&wipeInteractive&&wipeManualProgress>=0.995){CancelPageWipe();Repaint();}
    }
    void PaintWipeFrame()
    {
        if(wipeOldPage==null){wipeTimer.Stop();return;}
        if(WipeProgress()>=1){CancelPageWipe();Repaint();return;}
        Repaint();
    }
    void AutoTurn(int direction)
    {
        switch(opt.自动翻页方式)
        {
            case TurnMode.按行:
                ScrollByPixels(direction*(double)Step*opt.自动每次翻行数);
                break;
            case TurnMode.像素位移:
                ScrollByPixels(direction*opt.自动滚动距离);
                break;
            case TurnMode.擦除:
                StartWipeTurn(direction,Math.Max(1,opt.每行毫秒));
                break;
            default:
                MoveFullPage(direction);
                break;
        }
    }

    int PreviousRowStart(int from)
    {
        if (history.Count != 0) return history.Pop();
        return PreviousFittingRowStart(from);
    }

    int PreviousRowStartForPage(int from)
    {
        if(from<=0)return 0;
        return PreviousFittingRowStart(from);
    }

    int BackwardPageDistance()
    {
        int distance=0,current=pos;
        while(current>0&&distance<BodyTextHeight)
        {
            int previous=PreviousRowStartForPage(current);
            if(previous>=current)break;
            distance+=AdvanceToRow(current);
            current=previous;
        }
        return Math.Max(Step,distance);
    }

    void ScrollByPixels(double delta)
    {
        CancelPageWipe();
        int old = pos;double offset = pixelOffset + delta;
        if (delta > 0 && end >= body.Length) { Finish(); return; }
        int next = end;
        int advance = IsHorizontalScroll?HorizontalScrollDistance:AdvanceToRow(next);
        while (offset + 1e-9 >= advance && next < body.Length)
        {
            history.Push(pos);
            pos = next;
            offset -= advance;
            next = LayoutRow(pos, false);
            advance = IsHorizontalScroll?HorizontalScrollDistance:AdvanceToRow(next);
        }
        if (delta > 0 && next >= body.Length) offset = 0;
        while (offset < -1e-9 && pos > 0)
        {
            int current = pos;
            pos = PreviousRowStart(pos);
            offset += IsHorizontalScroll?HorizontalScrollDistance:AdvanceToRow(current);
        }
        offset = Math.Max(0, offset);
        if (pos == old && Math.Abs(pixelOffset - offset) < 1e-9) return;
        pixelOffset = offset;
        PageTurned();
        Render();
    }
}
