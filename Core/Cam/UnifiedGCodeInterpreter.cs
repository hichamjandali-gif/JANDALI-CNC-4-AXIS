using System.Globalization;
using System.Text.RegularExpressions;

namespace JandaliCnc4Axis.Core.Cam;

public sealed record GCodeOffset(double X = 0, double Y = 0, double Z = 0);
public sealed record GCodeModalSnapshot(
    bool Inches, bool Absolute, bool AbsoluteArcCenter, int Plane, int Motion,
    int WorkSystem, int CutterCompensation, bool ToolLengthEnabled, double ToolLength,
    double FeedRate, int FeedMode, int CannedCycle, double? CycleR, double? CycleZ,
    double? CycleQ, double? CycleP, bool ReturnToInitialPlane, GCodeOffset LocalOffset,
    GCodeOffset G92Offset, double? SpindleRpm, bool SpindleOn,
    int PathControlMode = 64, int SourceLine = 0);

public sealed record UnifiedGCodeOptions
{
    public IReadOnlyDictionary<int, GCodeOffset> WorkOffsets { get; init; } =
        new Dictionary<int, GCodeOffset> { [54] = new GCodeOffset() };
    public IReadOnlyDictionary<int, double> ToolLengthOffsets { get; init; } = new Dictionary<int, double>();
    public IReadOnlyDictionary<int, double> ToolDiameterOffsets { get; init; } = new Dictionary<int, double>();
    public double MaximumArcStepDegrees { get; init; } = 5;
    public double GeometryTolerance { get; init; } = 0.02;
    public GCodeModalSnapshot? InitialModalState { get; init; }
    public ToolpathPosition? InitialMachinePosition { get; init; }
    public ToolpathPosition? InitialWorkPosition { get; init; }
    public bool AllowModalOnlyProgram { get; init; }
}

public sealed record UnifiedGCodeResult(
    ExternalGCodeProgram Program,
    IReadOnlyList<GCodeModalSnapshot> ModalStates,
    ToolpathPosition FinalMachinePosition,
    ToolpathPosition FinalWorkPosition)
{
    public bool IsValid => Program.IsValid;
}

/// <summary>
/// Authoritative, deterministic, offline G-code interpreter for the explicitly supported
/// JANDALI dialect subset. All coordinates in Program.Moves are machine-space millimetres.
/// No controller transport or hardware output is reachable from this class.
/// </summary>
public static class UnifiedGCodeInterpreter
{
    private static readonly Regex Word = new(@"([A-Z])([+-]?(?:\d+(?:\.\d*)?|\.\d+))",
        RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private const double Epsilon = 1e-8;

    public static UnifiedGCodeResult Interpret(string? code, string sourceName = "External program",
        UnifiedGCodeOptions? options = null)
    {
        options ??= new UnifiedGCodeOptions();
        if (!double.IsFinite(options.MaximumArcStepDegrees) || options.MaximumArcStepDegrees <= 0 ||
            options.MaximumArcStepDegrees > 45 || !double.IsFinite(options.GeometryTolerance) ||
            options.GeometryTolerance <= 0)
            throw new ArgumentOutOfRangeException(nameof(options));

        var errors = new List<ExternalGCodeIssue>();
        var warnings = new HashSet<string>(StringComparer.Ordinal);
        var lines = new List<ExternalGCodeLine>();
        var moves = new List<ExternalGCodeMove>();
        var snapshots = new List<GCodeModalSnapshot>();
        var initial = options.InitialModalState;
        var programmed = options.InitialWorkPosition ?? new ToolpathPosition(0, 0, 0);
        var machine = options.InitialMachinePosition ?? new ToolpathPosition(0, 0, 0);
        var inches = initial?.Inches ?? false; var absolute = initial?.Absolute ?? true;
        var arcAbsolute = initial?.AbsoluteArcCenter ?? false;
        var plane = initial?.Plane ?? 17; var motion = initial?.Motion ?? 0;
        var feedMode = initial?.FeedMode ?? 94; var feed = initial?.FeedRate ?? 0;
        var pathControlMode = initial?.PathControlMode ?? 64;
        var spindleRpm = initial?.SpindleRpm; var spindleOn = initial?.SpindleOn ?? false; var ended = false;
        var workSystem = initial?.WorkSystem ?? 54;
        var local = initial?.LocalOffset ?? new GCodeOffset();
        var g92 = initial?.G92Offset ?? new GCodeOffset();
        var toolLengthEnabled = initial?.ToolLengthEnabled ?? false;
        var toolLength = initial?.ToolLength ?? 0;
        var cutterComp = initial?.CutterCompensation ?? 40; var cutterRadius = 0d; var cutterCancelPending = false;
        var cycle = initial?.CannedCycle ?? 0;
        double? cycleR = initial?.CycleR, cycleZ = initial?.CycleZ, cycleQ = initial?.CycleQ, cycleP = initial?.CycleP;
        var returnInitial = initial?.ReturnToInitialPlane ?? true;
        var sourceLines = (code ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        if (string.IsNullOrWhiteSpace(code))
            AddError(1, "EMPTY", "G-code file is empty.");

        for (var index = 0; index < sourceLines.Length && !string.IsNullOrWhiteSpace(code); index++)
        {
            var raw = sourceLines[index]; var line = index + 1;
            if (!Balanced(raw)) { AddError(line, "COMMENT_UNBALANCED", "Parenthesis comments must be balanced."); lines.Add(new(line, raw, null)); continue; }
            var clean = StripComments(raw).Trim();
            if (clean.Length == 0 || clean == "%") { lines.Add(new(line, raw, null)); continue; }
            if (clean.StartsWith('/')) clean = clean[1..].TrimStart();
            var star = clean.IndexOf('*'); if (star >= 0) clean = clean[..star];
            if (ended) { if (clean.Length > 0) AddError(line, "AFTER_END", "Commands after M2/M30 are rejected."); lines.Add(new(line, raw, null)); continue; }
            var matches = Word.Matches(clean);
            var residue = Word.Replace(clean, "").Replace(" ", "").Replace("\t", "");
            if (residue.Length != 0) { AddError(line, "SYNTAX", $"Unsupported text '{residue}'."); lines.Add(new(line, raw, null)); continue; }

            var words = new Dictionary<char, double>(); var gs = new List<double>(); var ms = new List<int>();
            foreach (Match match in matches)
            {
                var letter = char.ToUpperInvariant(match.Groups[1].Value[0]);
                if (!double.TryParse(match.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) || !double.IsFinite(value))
                { AddError(line, "NON_FINITE", $"Word {letter} must be finite."); continue; }
                if (letter is 'N' or 'O') continue;
                if (letter == 'G') { gs.Add(value); continue; }
                if (letter == 'M') { if (Math.Abs(value - Math.Round(value)) > Epsilon) AddError(line, "M_FORMAT", "M codes must be integers."); else ms.Add((int)value); continue; }
                if (letter is 'X' or 'Y' or 'Z' or 'I' or 'J' or 'K' or 'R' or 'F' or 'S' or 'P' or 'Q' or 'D' or 'H' or 'T' or 'A')
                { if (!words.TryAdd(letter, value)) AddError(line, "DUPLICATE_WORD", $"Duplicate {letter} word."); continue; }
                AddError(line, "UNSUPPORTED_WORD", $"Word {letter} is unsupported.");
            }
            if (errors.Any(e => e.LineNumber == line)) { lines.Add(new(line, raw, null)); continue; }

            var groups = new (string Name, double[] Codes)[]
            {
                ("motion", new[]{0d,1d,2d,3d}), ("plane",new[]{17d,18d,19d}),
                ("units",new[]{20d,21d}), ("distance",new[]{90d,91d}),
                ("arc-center",new[]{90.1d,91.1d}), ("work-offset",Enumerable.Range(54,6).Select(x=>(double)x).ToArray()),
                ("cutter-comp",new[]{40d,41d,42d}), ("tool-length",new[]{43d,49d}),
                ("feed-mode",new[]{93d,94d,95d}), ("cycle",new[]{80d,81d,82d,83d}),
                ("return-plane",new[]{98d,99d}), ("path-control",new[]{61d,64d})
            };
            foreach (var group in groups)
                if (gs.Where(g=>group.Codes.Any(c=>Near(g,c))).Select(g=>group.Codes.First(c=>Near(g,c))).Distinct().Count()>1)
                    AddError(line,"MODAL_CONFLICT",$"Conflicting G codes in {group.Name} modal group.");
            if (ms.Where(m=>m is 3 or 4 or 5).Distinct().Count()>1) AddError(line,"M_MODAL_CONFLICT","Conflicting spindle M codes.");

            foreach (var g in gs)
            {
                if (Near(g,0)||Near(g,1)||Near(g,2)||Near(g,3)) motion=(int)g;
                else if (Near(g,17)||Near(g,18)||Near(g,19)) plane=(int)g;
                else if (Near(g,20)) inches=true;
                else if (Near(g,21)) inches=false;
                else if (Near(g,90)) absolute=true;
                else if (Near(g,91)) absolute=false;
                else if (Near(g,90.1)) arcAbsolute=true;
                else if (Near(g,91.1)) arcAbsolute=false;
                else if (Near(g,94)) feedMode=94;
                else if (Near(g,61)||Near(g,64)) pathControlMode=(int)g;
                else if (Near(g,93)||Near(g,95)) AddError(line,"FEED_MODE_UNSUPPORTED",$"G{g:0.###} feed mode is not yet implemented; use G94.");
                else if (g>=54 && g<=59 && Near(g,Math.Round(g))) workSystem=(int)g;
                else if (Near(g,52)) { var delta=OffsetFromWords(words,inches); local=new(words.ContainsKey('X')?delta.X:local.X,words.ContainsKey('Y')?delta.Y:local.Y,words.ContainsKey('Z')?delta.Z:local.Z); }
                else if (Near(g,92)) { if(!words.Keys.Any(k=>k is 'X' or 'Y' or 'Z')) AddError(line,"G92_PARAMETERS","G92 requires at least one axis word."); else g92=ComputeG92(words, programmed, machine, GetWork(), local, toolLengthEnabled?toolLength:0, inches); }
                else if (Near(g,92.1)) g92=new GCodeOffset();
                else if (Near(g,43))
                {
                    if (!words.TryGetValue('H',out var h) || Math.Abs(h-Math.Round(h))>Epsilon || !options.ToolLengthOffsets.TryGetValue((int)Math.Round(h),out toolLength))
                        AddError(line,"TOOL_LENGTH_MISSING","G43 requires an explicit H register present in the supplied tool-length table.");
                    else toolLengthEnabled=true;
                }
                else if (Near(g,49)) { toolLengthEnabled=false; toolLength=0; }
                else if (Near(g,40)) { if(cutterComp!=40) cutterCancelPending=true; cutterComp=40; cutterRadius=0; }
                else if (Near(g,41)||Near(g,42))
                {
                    cutterComp=(int)g;
                    if (!words.TryGetValue('D',out var d) || Math.Abs(d-Math.Round(d))>Epsilon ||
                        !options.ToolDiameterOffsets.TryGetValue((int)Math.Round(d),out var diameter) || diameter<=0)
                        AddError(line,"CUTTER_DIAMETER_MISSING","G41/G42 requires an explicit D register with a positive tool diameter.");
                    else cutterRadius=diameter/2;
                }
                else if (Near(g,80)) { cycle=0; cycleR=cycleZ=cycleQ=cycleP=null; }
                else if (Near(g,81)||Near(g,82)||Near(g,83)) cycle=(int)g;
                else if (Near(g,98)) returnInitial=true;
                else if (Near(g,99)) returnInitial=false;
                else AddError(line,"UNSUPPORTED_G",$"G{g:0.###} is not supported by this interpreter.");
            }
            
            if (words.TryGetValue('F',out var f))
            { if(f<=0) AddError(line,"INVALID_FEED","F must be positive."); else feed=f*(inches?25.4:1); }
            if (words.TryGetValue('S',out var s))
            { if(s<0) AddError(line,"INVALID_SPINDLE","S cannot be negative."); else spindleRpm=s; }
            foreach(var m in ms)
            {
                if(m is 3 or 4) spindleOn=true; else if(m==5) spindleOn=false;
                else if(m==2||m==30) ended=true;
                else if(m is 7 or 8 or 9) warnings.Add("Coolant M-code is parsed as state metadata only; no physical output exists.");
                else if(m is 0 or 1) warnings.Add("Program pause is retained as a semantic event; no controller execution occurs.");
                else if(m==6) warnings.Add("M6 is operator-managed metadata only; automatic tool changing is not implemented.");
                else AddError(line,"UNSUPPORTED_M",$"M{m} is not supported.");
            }
            if (errors.Any(e=>e.LineNumber==line)) { lines.Add(new(line,raw,null)); continue; }

            var scale=inches?25.4:1;
            if(words.TryGetValue('P',out var p)) cycleP=p;
            if(words.TryGetValue('Q',out var q)) cycleQ=q*scale;
            if(words.TryGetValue('R',out var r)) cycleR=r*scale;
            if(words.TryGetValue('Z',out var zword)) cycleZ=zword*scale;
            var startMachine=machine;
            var targetProgram=new ToolpathPosition(
                words.TryGetValue('X',out var x)?(absolute?x*scale:programmed.X+x*scale):programmed.X,
                words.TryGetValue('Y',out var y)?(absolute?y*scale:programmed.Y+y*scale):programmed.Y,
                words.TryGetValue('Z',out var z)?(absolute?z*scale:programmed.Z+z*scale):programmed.Z,
                words.TryGetValue('A',out var a)?(absolute?a:(programmed.A??0)+a):programmed.A);
            if(workSystem!=54 && !options.WorkOffsets.ContainsKey(workSystem)) AddError(line,"WORK_OFFSET_MISSING",$"G{workSystem} requires an explicitly configured work offset.");
            var coordinateOnly=gs.Any(g=>Near(g,52)||Near(g,92)||Near(g,92.1));
            var offset=GetWork();
            ToolpathPosition ToMachine(ToolpathPosition pnt)=>new(
                pnt.X+offset.X+local.X+g92.X,
                pnt.Y+offset.Y+local.Y+g92.Y,
                pnt.Z+offset.Z+local.Z+g92.Z+(toolLengthEnabled?toolLength:0), pnt.A);
            var targetMachine=ToMachine(targetProgram);
            var moveIndex=(int?)null;
            var hasAxis=words.ContainsKey('X')||words.ContainsKey('Y')||words.ContainsKey('Z')||words.ContainsKey('A');
            if(cutterCancelPending && hasAxis)
            {
                if(feed<=0) AddError(line,"COMP_LEADOUT_FEED","G40 cancellation requires a positive feed for the compensation lead-out.");
                else { var unoffsetStart=ToMachine(programmed); Emit(ToolpathMoveKind.LeadOut,unoffsetStart,feed,motion); startMachine=unoffsetStart; cutterCancelPending=false; }
            }
            if(cycle!=0 && hasAxis && !coordinateOnly)
            {
                if(plane!=17) AddError(line,"CYCLE_PLANE","G81/G82/G83 are supported only in G17 drilling orientation.");
                if(!cycleR.HasValue||!cycleZ.HasValue||feed<=0) AddError(line,"CYCLE_PARAMETERS","Drilling cycle requires explicit R, Z and positive F.");
                if(cycle==83&&(!cycleQ.HasValue||cycleQ<=0)) AddError(line,"CYCLE_Q","G83 requires positive Q peck depth.");
                if(cycle==82&&(!cycleP.HasValue||cycleP<0)) AddError(line,"CYCLE_P","G82 requires non-negative P dwell.");
                if(!errors.Any(e=>e.LineNumber==line))
                {
                    var initialZ=machine.Z; var rMachine=cycleR!.Value+offset.Z+local.Z+g92.Z+(toolLengthEnabled?toolLength:0);
                    var depthMachine=cycleZ!.Value+offset.Z+local.Z+g92.Z+(toolLengthEnabled?toolLength:0);
                    var xy=new ToolpathPosition(targetMachine.X,targetMachine.Y,machine.Z);
                    Emit(ToolpathMoveKind.Rapid,new(xy.X,xy.Y,rMachine),0);
                    if(cycle==83)
                    {
                        var direction=Math.Sign(depthMachine-rMachine); var cursor=rMachine;
                        while(Math.Abs(depthMachine-cursor)>Epsilon)
                        { var next=cursor+direction*Math.Min(cycleQ!.Value,Math.Abs(depthMachine-cursor)); Emit(ToolpathMoveKind.Cutting,new(xy.X,xy.Y,next),feed); cursor=next; if(Math.Abs(depthMachine-cursor)>Epsilon) Emit(ToolpathMoveKind.Rapid,new(xy.X,xy.Y,rMachine),0); }
                    }
                    else Emit(ToolpathMoveKind.Cutting,new(xy.X,xy.Y,depthMachine),feed);
                    if(cycle==82) warnings.Add($"Line {line}: G82 P{cycleP} dwell is retained as metadata; dwell timing is not included in the preview estimate.");
                    Emit(ToolpathMoveKind.Rapid,new(xy.X,xy.Y,returnInitial?initialZ:rMachine),0);
                    machine=new(xy.X,xy.Y,returnInitial?initialZ:rMachine); programmed=targetProgram;
                }
            }
            else if(!coordinateOnly && (hasAxis || (motion is 2 or 3 && (words.ContainsKey('I')||words.ContainsKey('J')||words.ContainsKey('K')||words.ContainsKey('R')))))
            {
                if(motion is 2 or 3)
                {
                    if(cutterComp!=40) AddError(line,"COMP_ARC_UNSUPPORTED","G41/G42 compensation on arcs is not supported in this phase. Cancel compensation with G40 before an arc.");
                    List<ToolpathPosition> arcPoints = new();
                    if(!errors.Any(e=>e.LineNumber==line) && !TryArc(startMachine,targetMachine,words,scale,plane,arcAbsolute,motion==2,options.MaximumArcStepDegrees,out arcPoints))
                        AddError(line,"ARC_INVALID",$"G{motion} arc is invalid in G{plane}; center/radius consistency failed.");
                    else if(!errors.Any(e=>e.LineNumber==line))
                    {
                        moveIndex=moves.Count;
                        foreach(var point in arcPoints) Emit(ToolpathMoveKind.Cutting,point,feed,motion);
                        machine=targetMachine; programmed=targetProgram;
                    }
                }
                else
                {
                    var kind=motion==0?ToolpathMoveKind.Rapid:ToolpathMoveKind.Cutting;
                    if(cutterComp!=40 && kind==ToolpathMoveKind.Cutting)
                    {
                        if(plane!=17) AddError(line,"COMP_PLANE","G41/G42 cutter compensation currently requires G17.");
                        else
                        {
                            var dx=targetMachine.X-startMachine.X; var dy=targetMachine.Y-startMachine.Y; var length=Math.Sqrt(dx*dx+dy*dy);
                            if(length<=Epsilon) AddError(line,"COMP_ZERO_LENGTH","Cutter compensation cannot offset a zero-length segment.");
                            else
                            {
                                var side=cutterComp==41?1:-1; var ox=-dy/length*cutterRadius*side; var oy=dx/length*cutterRadius*side;
                                startMachine=new(startMachine.X+ox,startMachine.Y+oy,startMachine.Z);
                                targetMachine=new(targetMachine.X+ox,targetMachine.Y+oy,targetMachine.Z);
                            }
                        }
                    }
                    if(!errors.Any(e=>e.LineNumber==line))
                    { moveIndex=moves.Count; if(cutterComp!=40 && kind==ToolpathMoveKind.Cutting && Math.Sqrt(Math.Pow(startMachine.X-machine.X,2)+Math.Pow(startMachine.Y-machine.Y,2))>Epsilon) Emit(ToolpathMoveKind.LeadIn,startMachine,feed,motion); else machine=startMachine; Emit(kind,targetMachine,feed,motion); machine=targetMachine; programmed=targetProgram; }
                }
            }
            snapshots.Add(new(inches,absolute,arcAbsolute,plane,motion,workSystem,cutterComp,toolLengthEnabled,toolLength,feed,feedMode,cycle,cycleR,cycleZ,cycleQ,cycleP,returnInitial,local,g92,spindleRpm,spindleOn,pathControlMode,line));
            lines.Add(new(line,raw,moveIndex,ms.Contains(0)?0:ms.Contains(1)?1:null,true,ms.ToArray(),spindleRpm,spindleOn));

            void Emit(ToolpathMoveKind kind,ToolpathPosition end,double rate,int code=0)
            {
                if(!Finite(end)||!Finite(machine)){AddError(line,"COORDINATE_OVERFLOW","Transformed machine coordinates must be finite.");return;}
                if(kind==ToolpathMoveKind.Cutting&&rate<=0){AddError(line,"FEED_REQUIRED","Cutting move requires a positive modal feed.");return;}
                var indexMove=moves.Count;
                moves.Add(new(line,kind,machine,end,rate,spindleRpm,spindleOn,code));
                machine=end;
            }
        }

        if(cutterCancelPending) AddError(sourceLines.Length,"COMP_LEADOUT_REQUIRED","G40 was selected but no explicit motion block completed the compensation lead-out.\n");
        if(moves.Count==0&&errors.Count==0&&!options.AllowModalOnlyProgram)
            AddError(1,"NO_MOTION","No supported motion was found.");
        if(!ended) warnings.Add("No M2/M30 program-end code was found; end-of-file was used for offline preview.");
        var finalWork=new ToolpathPosition(machine.X-GetWork().X-local.X-g92.X,
            machine.Y-GetWork().Y-local.Y-g92.Y,
            machine.Z-GetWork().Z-local.Z-g92.Z-(toolLengthEnabled?toolLength:0), machine.A);
        var program=new ExternalGCodeProgram(sourceName,lines,moves,errors,warnings.ToArray(),inches,
            options.AllowModalOnlyProgram);
        return new(program,snapshots,machine,finalWork);

        GCodeOffset GetWork()
        {
            if(options.WorkOffsets.TryGetValue(workSystem,out var value)) return value;
            if(workSystem==54) return new GCodeOffset();
            
            return new GCodeOffset();
        }
        GCodeOffset OffsetFromWords(Dictionary<char,double> w,bool useInches)=>new(
            w.GetValueOrDefault('X')*(useInches?25.4:1),w.GetValueOrDefault('Y')*(useInches?25.4:1),w.GetValueOrDefault('Z')*(useInches?25.4:1));
        GCodeOffset ComputeG92(Dictionary<char,double>w,ToolpathPosition prog,ToolpathPosition mach,GCodeOffset work,GCodeOffset loc,double length,bool useInches)
        {
            var scale92=useInches?25.4:1;
            return new(w.ContainsKey('X')?mach.X-work.X-loc.X-w['X']*scale92:g92.X,
                w.ContainsKey('Y')?mach.Y-work.Y-loc.Y-w['Y']*scale92:g92.Y,
                w.ContainsKey('Z')?mach.Z-work.Z-loc.Z-w['Z']*scale92-length:g92.Z);
        }
        void AddError(int n,string c,string m)=>errors.Add(new(n,c,m));
    }

    private static bool TryArc(ToolpathPosition start,ToolpathPosition end,Dictionary<char,double>w,double scale,int plane,bool absoluteCenter,bool clockwise,double maxStepDegrees,out List<ToolpathPosition> points)
    {
        points=new(); char iu,iv; double su,sv,eu,ev,otherStart,otherEnd;
        switch(plane)
        {
            case 17:iu='I';iv='J';su=start.X;sv=start.Y;eu=end.X;ev=end.Y;otherStart=start.Z;otherEnd=end.Z;break;
            case 18:iu='I';iv='K';su=start.X;sv=start.Z;eu=end.X;ev=end.Z;otherStart=start.Y;otherEnd=end.Y;break;
            case 19:iu='J';iv='K';su=start.Y;sv=start.Z;eu=end.Y;ev=end.Z;otherStart=start.X;otherEnd=end.X;break;
            default:return false;
        }
        if(!w.ContainsKey(iu)&&!w.ContainsKey(iv)&&!w.ContainsKey('R'))return false;
        double cu,cv;
        if(w.TryGetValue('R',out var rw))
        {
            var radius=Math.Abs(rw*scale);var dx=eu-su;var dy=ev-sv;var chord=Math.Sqrt(dx*dx+dy*dy);
            if(radius<=Epsilon||chord<=Epsilon||chord>2*radius+1e-6)return false;
            var h=Math.Sqrt(Math.Max(0,radius*radius-chord*chord/4));var mx=(su+eu)/2;var my=(sv+ev)/2;
            var candidates=new[]{(U:mx-dy/chord*h,V:my+dx/chord*h),(U:mx+dy/chord*h,V:my-dx/chord*h)};
            var valid=candidates.Select(c=>(c.U,c.V,Sw:Sweep(su,sv,eu,ev,c.U,c.V,clockwise)))
                .Where(c=>rw>=0?Math.Abs(c.Sw)<=Math.PI+1e-6:Math.Abs(c.Sw)>=Math.PI-1e-6)
                .OrderBy(c=>Math.Abs(c.Sw)).FirstOrDefault();
            cu=valid.U;cv=valid.V;
        }
        else {var a=w.GetValueOrDefault(iu)*scale;var b=w.GetValueOrDefault(iv)*scale;cu=absoluteCenter?a:su+a;cv=absoluteCenter?b:sv+b;}
        var r0=Math.Sqrt(Math.Pow(su-cu,2)+Math.Pow(sv-cv,2));var r1=Math.Sqrt(Math.Pow(eu-cu,2)+Math.Pow(ev-cv,2));
        if(r0<=Epsilon||Math.Abs(r0-r1)>Math.Max(0.02,r0*0.002))return false;
        var sweep=Sweep(su,sv,eu,ev,cu,cv,clockwise);var count=Math.Clamp((int)Math.Ceiling(Math.Abs(sweep)*180/Math.PI/maxStepDegrees),1,20000);
        var angle0=Math.Atan2(sv-cv,su-cu);
        for(var i=1;i<=count;i++)
        {
            var t=(double)i/count;var a=angle0+sweep*t;var pU=cu+r0*Math.Cos(a);var pV=cv+r0*Math.Sin(a);var other=otherStart+(otherEnd-otherStart)*t;
            var point=plane switch{17=>new ToolpathPosition(pU,pV,other),18=>new ToolpathPosition(pU,other,pV),_=>new ToolpathPosition(other,pU,pV)};
            var startA=start.A??0;var endA=end.A??startA;
            points.Add(new ToolpathPosition(point.X,point.Y,point.Z,startA+(endA-startA)*t));
        }
        points[^1]=end;return true;
    }
    private static double Sweep(double su,double sv,double eu,double ev,double cu,double cv,bool cw)
    {var a=Math.Atan2(sv-cv,su-cu);var b=Math.Atan2(ev-cv,eu-cu);var d=b-a;if(cw&&d>=0)d-=2*Math.PI;if(!cw&&d<=0)d+=2*Math.PI;if(Math.Abs(su-eu)<1e-7&&Math.Abs(sv-ev)<1e-7)d=cw?-2*Math.PI:2*Math.PI;return d;}
    private static bool Finite(ToolpathPosition p)=>double.IsFinite(p.X)&&double.IsFinite(p.Y)&&double.IsFinite(p.Z)&&(!p.A.HasValue||double.IsFinite(p.A.Value));
    private static bool Near(double a,double b)=>Math.Abs(a-b)<Epsilon;
    private static bool Balanced(string s){var d=0;foreach(var c in s){if(c==';'&&d==0)break;if(c=='(')d++;if(c==')'&&--d<0)return false;}return d==0;}
    private static string StripComments(string s){var b=new System.Text.StringBuilder();var d=0;foreach(var c in s){if(c==';'&&d==0)break;if(c=='('){d++;continue;}if(c==')'&&d>0){d--;continue;}if(d==0)b.Append(c);}return b.ToString();}
}
