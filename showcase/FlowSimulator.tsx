import React, { useEffect, useMemo, useRef, useState } from "react";

export type NodeId =
  | "n-navbar"
  | "n-command"
  | "n-decision"
  | "n-navigator"
  | "n-cache"
  | "n-noop"
  | "n-template"
  | "n-view"
  | "n-dispatcher"
  | "n-handle";

type EdgeId =
  | "e-click"
  | "e-exec"
  | "e-handled"
  | "e-noop"
  | "e-get"
  | "e-assign"
  | "e-notify"
  | "e-render"
  | "e-hook";

type NodeState = "idle" | "processing" | "success" | "warning" | "error";
type NodeKind = "ui" | "core" | "data" | "infra" | "decision";
type LogType = "info" | "ok" | "warn" | "err";
type ScenarioKey = "standard" | "burst" | "failure";

interface NodeDef {
  id: NodeId;
  title: string;
  sub: string[];
  kind: NodeKind;
  x: number;
  y: number;
  w: number;
  h: number;
}

interface EdgeDef {
  id: EdgeId;
  from: NodeId;
  to: NodeId;
  label: string;
}

interface Step {
  title: string;
  detail: string;
  active: NodeId[];
  edges: EdgeId[];
  flow: EdgeId[];
  states: Partial<Record<NodeId, NodeState>>;
  cache?: string[];
  log: string;
  type: LogType;
}

interface Scenario {
  title: string;
  steps: Step[];
}

interface LogEntry {
  time: number;
  text: string;
  type: LogType;
}

interface Point {
  x: number;
  y: number;
}

const NODES: NodeDef[] = [
  { id: "n-navbar", title: "NavigationBar", sub: ["Controls/NavigationBar.xaml", "Click → ViewType.DTC"], kind: "ui", x: 28, y: 36, w: 206, h: 88 },
  { id: "n-command", title: "UpadteCurrentViewModelCommand", sub: ["Commands/UpdateCurrentViewModelCommand.cs", "Execute(object parameter)"], kind: "core", x: 290, y: 36, w: 224, h: 88 },
  { id: "n-decision", title: "ViewType handled?", sub: ["Solution · DTC · Login", "vs New · HEXView · Plot · Map"], kind: "decision", x: 566, y: 28, w: 176, h: 108 },
  { id: "n-navigator", title: "Navigator._CurrentViewModel", sub: ["state/Navigator/Navigator.cs", "raises CurrentViewModel"], kind: "core", x: 802, y: 36, w: 214, h: 88 },
  { id: "n-cache", title: "Singleton ViewModel Cache", sub: ["DTCViewModel.GetInstance()", "LoginViewModel · solutionsViewModel"], kind: "data", x: 286, y: 206, w: 232, h: 104 },
  { id: "n-noop", title: "Silent no-op", sub: ["no switch case → UI unchanged"], kind: "decision", x: 558, y: 220, w: 192, h: 76 },
  { id: "n-template", title: "App.xaml DataTemplate", sub: ["DataType=\"{x:Type viewModel:DTCViewModel}\"", "→ Views/DTC.xaml"], kind: "ui", x: 802, y: 206, w: 214, h: 88 },
  { id: "n-view", title: "Rendered View", sub: ["DTC / Solutions / LogIN UserControl"], kind: "ui", x: 802, y: 368, w: 214, h: 84 },
  { id: "n-dispatcher", title: "Dispatcher / AppDomain Hooks", sub: ["App.xaml.cs OnStartup", "UnhandledException += …"], kind: "infra", x: 28, y: 206, w: 206, h: 96 },
  { id: "n-handle", title: "HandleException(e)", sub: ["MessageBox.Show(", "\"An error occurred: …\")"], kind: "core", x: 28, y: 366, w: 206, h: 92 },
];

const EDGES: EdgeDef[] = [
  { id: "e-click", from: "n-navbar", to: "n-command", label: "CommandParameter" },
  { id: "e-exec", from: "n-command", to: "n-decision", label: "Execute(ViewType)" },
  { id: "e-handled", from: "n-decision", to: "n-navigator", label: "Solution · DTC · Login" },
  { id: "e-noop", from: "n-decision", to: "n-noop", label: "New · HEXView · Plot · Map" },
  { id: "e-get", from: "n-command", to: "n-cache", label: "GetInstance()" },
  { id: "e-assign", from: "n-cache", to: "n-navigator", label: "_CurrentViewModel = vm" },
  { id: "e-notify", from: "n-navigator", to: "n-template", label: "PropertyChanged" },
  { id: "e-render", from: "n-template", to: "n-view", label: "DataTemplate" },
  { id: "e-hook", from: "n-dispatcher", to: "n-handle", label: "exception" },
];

const STUBS: { title: string; sub: string }[] = [
  { title: "Client.Domain", sub: "Models + ITool stub" },
  { title: "Client.API", sub: "API service stub" },
  { title: "Client.DTC", sub: "Tool service stub" },
  { title: "Client.Solutions", sub: "Tool stub · namespace typo" },
];

const SCENARIOS: Record<ScenarioKey, Scenario> = {
  standard: {
    title: "1 · Standard Flow (DTC)",
    steps: [
      {
        title: "NavigationBar click → ViewType.DTC",
        detail: "Button Command=\"{Binding UpadteCurrentViwModelCommand}\" CommandParameter=\"{x:Static Navi:ViewType.DTC}\"",
        active: ["n-navbar"], edges: ["e-click"], flow: ["e-click"],
        states: { "n-navbar": "processing" },
        log: "NavigationBar: click 'DTC' → CommandParameter = ViewType.DTC", type: "info",
      },
      {
        title: "UpadteCurrentViewModelCommand.Execute(parameter)",
        detail: "parameter is ViewType → cast → switch (viewType)",
        active: ["n-command"], edges: ["e-exec"], flow: ["e-exec"],
        states: { "n-command": "processing" },
        log: "UpadteCurrentViewModelCommand.Execute: parameter is ViewType.DTC", type: "info",
      },
      {
        title: "Switch matches ViewType.DTC",
        detail: "case ViewType.DTC: _navigator._CurrentViewModel = DTCViewModel.GetInstance();",
        active: ["n-decision"], edges: ["e-handled", "e-get"], flow: ["e-handled"],
        states: { "n-decision": "success" },
        log: "switch: case ViewType.DTC matched → calling DTCViewModel.GetInstance()", type: "ok",
      },
      {
        title: "DTCViewModel.GetInstance() — first call allocates",
        detail: "private static DTCViewModel currentView; if (currentView == null) currentView = new DTCViewModel(); return currentView;",
        active: ["n-cache"], edges: ["e-get", "e-assign"], flow: ["e-assign"],
        states: { "n-cache": "success" },
        cache: ["DTCViewModel: allocated (1 instance)", "LoginViewModel · solutionsViewModel: idle"],
        log: "DTCViewModel.GetInstance(): currentView == null → new DTCViewModel() allocated", type: "ok",
      },
      {
        title: "Navigator._CurrentViewModel = vm",
        detail: "setter assigns CurrentViewModel = value; then OnPropertyChanged(nameof(CurrentViewModel));",
        active: ["n-navigator"], edges: ["e-assign", "e-notify"], flow: ["e-notify"],
        states: { "n-navigator": "processing" },
        log: "Navigator._CurrentViewModel setter: CurrentViewModel = DTCViewModel instance", type: "info",
      },
      {
        title: "OnPropertyChanged(\"CurrentViewModel\")",
        detail: "ObservableObject.OnPropertyChanged → PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(\"CurrentViewModel\"))",
        active: ["n-navigator", "n-template"], edges: ["e-notify", "e-render"], flow: ["e-render"],
        states: { "n-template": "processing" },
        log: "ObservableObject.OnPropertyChanged(\"CurrentViewModel\") → WPF binding updates", type: "info",
      },
      {
        title: "DataTemplate resolves Views/DTC.xaml",
        detail: "App.xaml DataTemplate DataType=\"{x:Type viewModel:DTCViewModel}\" → <page:DTC/>",
        active: ["n-template", "n-view"], edges: ["e-render"], flow: ["e-render"],
        states: { "n-template": "success", "n-view": "success" },
        log: "App.xaml DataTemplate resolved: DTCViewModel → Views/DTC.xaml rendered", type: "ok",
      },
    ],
  },
  burst: {
    title: "2 · Burst / Singleton Reuse",
    steps: [
      {
        title: "Click DTC → first allocation",
        detail: "ViewType.DTC → DTCViewModel.GetInstance() → currentView == null → new DTCViewModel()",
        active: ["n-navbar", "n-command", "n-decision", "n-cache"],
        edges: ["e-click", "e-exec", "e-handled", "e-get"], flow: ["e-click", "e-exec"],
        states: { "n-navbar": "processing", "n-cache": "success" },
        cache: ["DTCViewModel: allocated (1)", "LoginViewModel · solutionsViewModel: not yet"],
        log: "Execute(ViewType.DTC): GetInstance() allocated DTCViewModel (new)", type: "ok",
      },
      {
        title: "Notify → render DTC view",
        detail: "Navigator raises PropertyChanged(\"CurrentViewModel\"); DataTemplate selects Views/DTC.xaml",
        active: ["n-navigator", "n-template", "n-view"],
        edges: ["e-assign", "e-notify", "e-render"], flow: ["e-notify", "e-render"],
        states: { "n-navigator": "processing", "n-template": "processing", "n-view": "success" },
        cache: ["DTCViewModel: allocated (1)", "LoginViewModel · solutionsViewModel: not yet"],
        log: "PropertyChanged #1: CurrentViewModel → DTCViewModel → rendered DTC view", type: "info",
      },
      {
        title: "Rapid click Solutions → second singleton",
        detail: "ViewType.Solution → solutionsViewModel.GetInstance() → allocates; Navigator updates again",
        active: ["n-command", "n-decision", "n-cache"],
        edges: ["e-exec", "e-handled", "e-get", "e-assign"], flow: ["e-exec", "e-assign"],
        states: { "n-cache": "success" },
        cache: ["DTCViewModel: cached (1)", "solutionsViewModel: allocated (1)", "LoginViewModel: not yet"],
        log: "Execute(ViewType.Solution): solutionsViewModel.GetInstance() allocated", type: "ok",
      },
      {
        title: "PropertyChanged burst #2 → Solutions view",
        detail: "Reuses Navigator notification path; App.xaml resolves Solutions DataTemplate",
        active: ["n-navigator", "n-template", "n-view"],
        edges: ["e-notify", "e-render"], flow: ["e-notify", "e-render"],
        states: { "n-template": "success", "n-view": "success" },
        cache: ["DTCViewModel: cached (1)", "solutionsViewModel: allocated (1)", "LoginViewModel: not yet"],
        log: "PropertyChanged #2: CurrentViewModel → solutionsViewModel → Solutions view", type: "info",
      },
      {
        title: "Click Login → third singleton",
        detail: "ViewType.Login → LoginViewModel.GetInstance() → allocates; Navigator updates again",
        active: ["n-command", "n-decision", "n-cache"],
        edges: ["e-exec", "e-handled", "e-get", "e-assign"], flow: ["e-exec", "e-assign"],
        states: { "n-cache": "success" },
        cache: ["DTCViewModel: cached (1)", "solutionsViewModel: cached (1)", "LoginViewModel: allocated (1)"],
        log: "Execute(ViewType.Login): LoginViewModel.GetInstance() allocated", type: "ok",
      },
      {
        title: "PropertyChanged burst #3 → LogIN view",
        detail: "LoginViewModel maps to Views/LogIN.xaml via DataTemplate",
        active: ["n-navigator", "n-template", "n-view"],
        edges: ["e-notify", "e-render"], flow: ["e-notify", "e-render"],
        states: { "n-template": "success", "n-view": "success" },
        cache: ["DTCViewModel: cached (1)", "solutionsViewModel: cached (1)", "LoginViewModel: allocated (1)"],
        log: "PropertyChanged #3: CurrentViewModel → LoginViewModel → LogIN view", type: "info",
      },
      {
        title: "Click DTC again → cached singleton reuse",
        detail: "DTCViewModel.GetInstance(): currentView != null → returns same instance (no allocation), view state preserved",
        active: ["n-navbar", "n-command", "n-cache"],
        edges: ["e-click", "e-exec", "e-get", "e-assign"], flow: ["e-get", "e-assign"],
        states: { "n-cache": "success", "n-navigator": "success", "n-view": "success" },
        cache: ["DTCViewModel: cached ↺ reused (1)", "solutionsViewModel: cached (1)", "LoginViewModel: cached (1)"],
        log: "Execute(ViewType.DTC): GetInstance() returned cached DTCViewModel (no new allocation)", type: "ok",
      },
    ],
  },
  failure: {
    title: "3 · Failure & Recovery",
    steps: [
      {
        title: "Click 2D View → ViewType.Plot",
        detail: "NavigationBar maps '2D View' (and 'Website') to ViewType.Plot",
        active: ["n-navbar", "n-command"],
        edges: ["e-click", "e-exec"], flow: ["e-click", "e-exec"],
        states: { "n-navbar": "processing", "n-command": "processing" },
        log: "NavigationBar: click '2D View' → CommandParameter = ViewType.Plot", type: "info",
      },
      {
        title: "Unhandled ViewType → silent no-op",
        detail: "switch has cases only for Solution, DTC, Login. Plot falls through with no default; UI does not change.",
        active: ["n-decision", "n-noop"],
        edges: ["e-noop"], flow: ["e-noop"],
        states: { "n-decision": "warning", "n-noop": "warning" },
        log: "switch: no case for ViewType.Plot (nor New/HEXView/Map) → silent no-op", type: "warn",
      },
      {
        title: "Simulated exception on UI thread",
        detail: "Example: NullReferenceException while a future SideTab binding walks an uninitialized model.",
        active: ["n-dispatcher"], edges: [], flow: [],
        states: { "n-dispatcher": "error", "n-noop": "warning" },
        log: "DispatcherUnhandledException raised: NullReferenceException (simulated)", type: "err",
      },
      {
        title: "Current_DispatcherUnhandledException → HandleException",
        detail: "HandleException(e.Exception) → MessageBox.Show($\"An error occurred: {exception.Message}\", \"Error\", …)",
        active: ["n-dispatcher", "n-handle"],
        edges: ["e-hook"], flow: ["e-hook"],
        states: { "n-dispatcher": "error", "n-handle": "processing" },
        log: "HandleException(exception): MessageBox.Show(\"An error occurred: …\")", type: "err",
      },
      {
        title: "e.Handled = true → app recovers",
        detail: "Dispatcher handler marks event handled; the prototype keeps running (non-UI AppDomain exceptions have no Handled flag).",
        active: ["n-handle"], edges: ["e-hook"], flow: [],
        states: { "n-handle": "success", "n-dispatcher": "success" },
        log: "Current_DispatcherUnhandledException: e.Handled = true → recovery; UI remains interactive", type: "ok",
      },
      {
        title: "Verify state retained",
        detail: "Navigator.CurrentViewModel stays on the last handled ViewModel; singleton cache is unchanged.",
        active: ["n-navigator", "n-cache"], edges: [], flow: [],
        states: { "n-navigator": "success", "n-cache": "success", "n-handle": "success" },
        log: "Recovery complete: Navigator state + singleton ViewModels intact", type: "ok",
      },
    ],
  },
};

const KIND_CLASSES: Record<NodeKind, string> = {
  ui: "border-sky-400/60",
  core: "border-violet-400/60",
  data: "border-orange-400/60",
  infra: "border-slate-400/60",
  decision: "border-rose-400/60 bg-gradient-to-b from-[#2a1230] to-[#1d0d24]",
};

const STATE_BADGE: Record<NodeState, string> = {
  idle: "bg-[#1d1d4f] border-[#3a3a7a] text-slate-400",
  processing: "bg-amber-400/20 border-amber-300 text-amber-200",
  success: "bg-emerald-400/20 border-emerald-400 text-emerald-200",
  warning: "bg-orange-400/20 border-orange-400 text-orange-200",
  error: "bg-rose-400/20 border-rose-400 text-rose-200",
};

const STATE_LABEL: Record<NodeState, string> = {
  idle: "idle",
  processing: "processing",
  success: "success",
  warning: "warning",
  error: "error",
};

function anchor(from: NodeDef, to: NodeDef, offset: number): Point {
  const cx1 = from.x + from.w / 2;
  const cy1 = from.y + from.h / 2;
  const cx2 = to.x + to.w / 2;
  const cy2 = to.y + to.h / 2;
  const dx = cx2 - cx1;
  const dy = cy2 - cy1;
  if (dx === 0 && dy === 0) return { x: cx1, y: cy1 };
  const hw = from.w / 2 + offset;
  const hh = from.h / 2 + offset;
  const scale = Math.min(hw / Math.max(Math.abs(dx), 1e-6), hh / Math.max(Math.abs(dy), 1e-6));
  return { x: cx1 + dx * scale, y: cy1 + dy * scale };
}

interface EdgeGeometry {
  id: EdgeId;
  d: string;
  labelX: number;
  labelY: number;
  label: string;
}

function buildEdges(): EdgeGeometry[] {
  const byId = new Map<NodeId, NodeDef>(NODES.map((n) => [n.id, n]));
  return EDGES.map((edge) => {
    const from = byId.get(edge.from);
    const to = byId.get(edge.to);
    if (!from || !to) return { id: edge.id, d: "", labelX: 0, labelY: 0, label: edge.label };
    const p1 = anchor(from, to, 4);
    const p2 = anchor(to, from, 4);
    return {
      id: edge.id,
      d: `M ${p1.x.toFixed(1)} ${p1.y.toFixed(1)} L ${p2.x.toFixed(1)} ${p2.y.toFixed(1)}`,
      labelX: (p1.x + p2.x) / 2,
      labelY: (p1.y + p2.y) / 2 - 6,
      label: edge.label,
    };
  });
}

export default function FlowSimulator(): React.ReactElement {
  const [scenarioKey, setScenarioKey] = useState<ScenarioKey>("standard");
  const [stepIndex, setStepIndex] = useState<number>(-1);
  const [playing, setPlaying] = useState<boolean>(false);
  const [logs, setLogs] = useState<LogEntry[]>([]);
  const [finished, setFinished] = useState<boolean>(false);
  const packetKeyRef = useRef<number>(0);

  const geometry = useMemo<EdgeGeometry[]>(() => buildEdges(), []);
  const geometryMap = useMemo<Map<EdgeId, EdgeGeometry>>(
    () => new Map(geometry.map((g) => [g.id, g])),
    [geometry],
  );

  const scenario = SCENARIOS[scenarioKey];
  const step: Step | undefined = stepIndex >= 0 ? scenario.steps[stepIndex] : undefined;

  const nodeStates = useMemo<Record<NodeId, NodeState>>(() => {
    const base = {} as Record<NodeId, NodeState>;
    NODES.forEach((n) => { base[n.id] = "idle"; });
    if (step) {
      (Object.keys(step.states) as NodeId[]).forEach((id) => {
        base[id] = step.states[id] ?? "idle";
      });
    }
    return base;
  }, [step]);

  const cacheText = useMemo<string[]>(() => {
    if (step?.cache) return step.cache;
    return ["DTCViewModel.GetInstance()", "LoginViewModel · solutionsViewModel"];
  }, [step]);

  useEffect(() => {
    if (!playing || !step) return;
    if (stepIndex >= scenario.steps.length - 1) {
      setPlaying(false);
      setFinished(true);
      return;
    }
    const timer = window.setTimeout(() => {
      const next = stepIndex + 1;
      const nextStep = scenario.steps[next];
      setStepIndex(next);
      packetKeyRef.current += 1;
      setLogs((prev) => [
        ...prev,
        { time: (prev.length + 1) * 420, text: nextStep.log, type: nextStep.type },
      ]);
    }, 1300);
    return () => window.clearTimeout(timer);
  }, [playing, step, stepIndex, scenario]);

  function resetToScenario(key: ScenarioKey): void {
    setPlaying(false);
    setFinished(false);
    setStepIndex(-1);
    setLogs([]);
    setScenarioKey(key);
    packetKeyRef.current += 1;
  }

  function handlePlay(): void {
    if (playing) {
      setPlaying(false);
      return;
    }
    if (finished || stepIndex >= scenario.steps.length - 1) {
      resetToScenario(scenarioKey);
      setStepIndex(0);
      setLogs([{ time: 420, text: scenario.steps[0].log, type: scenario.steps[0].type }]);
      setPlaying(true);
      return;
    }
    if (stepIndex < 0) {
      setStepIndex(0);
      setLogs([{ time: 420, text: scenario.steps[0].log, type: scenario.steps[0].type }]);
    }
    setPlaying(true);
  }

  function handleStepForward(): void {
    if (playing) return;
    if (stepIndex >= scenario.steps.length - 1) return;
    const next = stepIndex + 1;
    const nextStep = scenario.steps[next];
    setStepIndex(next);
    setFinished(next >= scenario.steps.length - 1);
    setLogs((prev) => [
      ...prev,
      { time: (prev.length + 1) * 420, text: nextStep.log, type: nextStep.type },
    ]);
  }

  const logColor: Record<LogType, string> = {
    info: "text-slate-200",
    ok: "text-emerald-200",
    warn: "text-orange-200",
    err: "text-rose-200",
  };

  return (
    <div className="min-h-screen bg-[#07071f] text-slate-100 [font-family:Inter,'Segoe_UI',system-ui,sans-serif]">
      <div className="mx-auto max-w-[1280px] px-5 py-7">
        <header className="mb-5 flex flex-wrap items-start justify-between gap-4">
          <div className="flex items-center gap-3.5">
            <div className="grid h-12 w-12 place-items-center rounded-xl bg-gradient-to-br from-[#ecb159] to-[#b06a10] text-[22px] font-extrabold text-[#1c1200] shadow-lg shadow-amber-500/20">
              FE
            </div>
            <div>
              <h1 className="text-[22px] font-bold tracking-wide">File Express — MVVM Flow Simulator</h1>
              <p className="mt-1 max-w-[640px] text-[13px] leading-relaxed text-slate-400">
                Interactive walkthrough of the real <code>Tunning-system-WPF</code> navigation kernel: NavigationBar → command → Navigator → singleton ViewModel → DataTemplate, plus the failure path.
              </p>
            </div>
          </div>
          <span className="whitespace-nowrap rounded-full border border-amber-400/40 bg-amber-400/10 px-3 py-1.5 text-[11px] font-bold uppercase tracking-wider text-[#ecb159]">
            Architecture prototype · net48 WPF
          </span>
        </header>

        <div className="mb-4 flex flex-wrap items-center gap-2.5 rounded-2xl border border-[#26265e] bg-[#0e0e2e] p-3">
          {(Object.keys(SCENARIOS) as ScenarioKey[]).map((key) => (
            <button
              key={key}
              type="button"
              onClick={() => resetToScenario(key)}
              className={
                "rounded-lg border px-3 py-2 text-[13px] transition " +
                (scenarioKey === key
                  ? "border-[#ecb159] bg-amber-400/15 text-amber-200"
                  : "border-[#26265e] bg-[#14143f] text-slate-200 hover:border-[#4c4c9e]")
              }
            >
              {SCENARIOS[key].title}
            </button>
          ))}
          <div className="flex-1" />
          <button type="button" onClick={handlePlay} className="rounded-lg border border-emerald-400/50 bg-emerald-400/15 px-3 py-2 text-[13px] font-semibold text-emerald-200">
            {playing ? "Pause" : finished ? "Replay" : "Play"}
          </button>
          <button type="button" onClick={handleStepForward} disabled={playing || stepIndex >= scenario.steps.length - 1} className="rounded-lg border border-[#26265e] bg-[#14143f] px-3 py-2 text-[13px] text-slate-200 disabled:opacity-40">
            Step
          </button>
          <button type="button" onClick={() => resetToScenario(scenarioKey)} className="rounded-lg border border-[#26265e] bg-[#14143f] px-3 py-2 text-[13px] text-slate-200">
            Reset
          </button>
          <span className="font-mono text-xs text-slate-400">
            Step {Math.max(0, stepIndex + 1)} / {scenario.steps.length}
          </span>
        </div>

        <div className="grid items-start gap-4 lg:grid-cols-[1fr_320px]">
          <div className="overflow-hidden rounded-2xl border border-[#26265e] bg-[#0e0e2e] p-3.5">
            <div className="overflow-x-auto">
              <div className="relative h-[640px] w-[1100px]">
                <svg className="pointer-events-none absolute inset-0 h-[640px] w-[1100px]" viewBox="0 0 1100 640">
                  <defs>
                    <marker id="arrow" viewBox="0 0 10 10" refX="8" refY="5" markerWidth="7" markerHeight="7" orient="auto-start-reverse">
                      <path d="M 0 0 L 10 5 L 0 10 z" fill="#55558f" />
                    </marker>
                    <marker id="arrowActive" viewBox="0 0 10 10" refX="8" refY="5" markerWidth="7" markerHeight="7" orient="auto-start-reverse">
                      <path d="M 0 0 L 10 5 L 0 10 z" fill="#ecb159" />
                    </marker>
                  </defs>
                  {geometry.map((g) => {
                    const active = !!step && step.edges.includes(g.id);
                    return (
                      <g key={g.id}>
                        <path
                          d={g.d}
                          fill="none"
                          stroke={active ? "#ecb159" : "#34346f"}
                          strokeWidth={active ? 3 : 2}
                          markerEnd={`url(#${active ? "arrowActive" : "arrow"})`}
                        />
                        {g.label && (
                          <text x={g.labelX} y={g.labelY} textAnchor="middle" fill="#8f8fc4" fontSize="10.5" fontFamily="ui-monospace,monospace">
                            {g.label}
                          </text>
                        )}
                      </g>
                    );
                  })}
                  {step?.flow.map((edgeId, idx) => {
                    const g = geometryMap.get(edgeId);
                    if (!g) return null;
                    return (
                      <circle key={`${packetKeyRef.current}-${idx}`} r="5" fill="#ecb159">
                        <animateMotion dur="0.52s" fill="freeze" path={g.d} repeatCount="1" />
                      </circle>
                    );
                  })}
                </svg>

                {NODES.map((n) => {
                  const state = nodeStates[n.id];
                  const isActive = !!step && step.active.includes(n.id);
                  const isSuccess = state === "success";
                  const isWarn = state === "warning";
                  const isErr = state === "error";
                  return (
                    <div
                      key={n.id}
                      style={{ left: n.x, top: n.y, width: n.w, height: n.h }}
                      className={
                        "absolute flex flex-col justify-center gap-0.5 rounded-xl border-[1.5px] px-3 py-2.5 transition " +
                        KIND_CLASSES[n.kind] +
                        " bg-gradient-to-b from-[#161644] to-[#10103a] " +
                        (isActive ? "ring-2 ring-[#ecb159] shadow-xl shadow-black/40 -translate-y-0.5 " : "") +
                        (isSuccess ? "ring-2 ring-emerald-400/60 " : "") +
                        (isWarn ? "ring-2 ring-orange-400/60 " : "") +
                        (isErr ? "ring-2 ring-rose-400/60 " : "")
                      }
                    >
                      <span className={"absolute -top-2 right-2 rounded-full border px-1.5 py-0.5 font-mono text-[9px] uppercase tracking-wide " + STATE_BADGE[state]}>
                        {STATE_LABEL[state]}
                      </span>
                      <div className="text-[13px] font-bold leading-tight">{n.title}</div>
                      {n.sub.map((line) => (
                        <div key={line} className="break-words font-mono text-[10px] leading-snug text-slate-400">
                          {line}
                        </div>
                      ))}
                    </div>
                  );
                })}

                <div className="absolute left-[30px] top-[520px] h-[96px] w-[1040px] rounded-xl border-[1.5px] border-dashed border-[#4a4a86] bg-[#14143f]/40 px-3 py-2">
                  <div className="mb-2 font-mono text-[10px] uppercase tracking-wider text-[#8f8fc4]">
                    Scaffolded net6.0 layer · not referenced by Client.WPF · illustrative only
                  </div>
                  <div className="grid grid-cols-4 gap-2.5">
                    {STUBS.map((s) => (
                      <div key={s.title} className="rounded-lg border-[1.5px] border-dashed border-[#55558f] bg-[#0f0f2d]/70 px-2.5 py-2 opacity-85">
                        <div className="text-xs font-bold">{s.title}</div>
                        <div className="mt-0.5 font-mono text-[9.5px] text-slate-400">{s.sub}</div>
                      </div>
                    ))}
                  </div>
                </div>
              </div>
            </div>
          </div>

          <aside className="flex flex-col gap-3.5">
            <div className="rounded-2xl border border-[#26265e] bg-[#0e0e2e] p-3.5">
              <h2 className="mb-2 text-[13px] uppercase tracking-wider text-slate-400">Current Step</h2>
              <div className="text-sm font-bold leading-snug">
                {step ? step.title : stepIndex < 0 && scenarioKey ? scenario.title : "Ready"}
              </div>
              <div className="mt-1.5 font-mono text-[11px] leading-relaxed text-indigo-200/80">
                {step ? step.detail : `${scenario.steps.length} steps · press Play or Step to trace the real MVVM wiring.`}
              </div>
            </div>
            <div className="rounded-2xl border border-[#26265e] bg-[#0e0e2e] p-3.5">
              <h2 className="mb-2 text-[13px] uppercase tracking-wider text-slate-400">Singleton Cache</h2>
              {cacheText.map((line) => (
                <div key={line} className="font-mono text-[11px] leading-relaxed text-orange-200/90">
                  {line}
                </div>
              ))}
            </div>
            <div className="rounded-2xl border border-[#26265e] bg-[#0e0e2e] p-3.5">
              <h2 className="mb-2 text-[13px] uppercase tracking-wider text-slate-400">Real Wiring Facts</h2>
              <div className="font-mono text-[11px] leading-relaxed text-slate-300">
                • 5 projects in Client.sln<br />
                • MainWindow mounts only SideTab at HEAD<br />
                • NavigationBar &amp; DataTemplate host not mounted<br />
                • 3 of 7 ViewType values handled<br />
                • Singleton GetInstance() caches per VM
              </div>
            </div>
          </aside>
        </div>

        <div className="mt-4 rounded-2xl border border-[#26265e] bg-[#0e0e2e] px-3.5 py-3">
          <h2 className="mb-2 text-[13px] uppercase tracking-wider text-slate-400">Live Event Log</h2>
          <div className="max-h-[240px] overflow-y-auto font-mono text-[11px] leading-relaxed">
            {logs.length === 0 ? (
              <div className="py-2 text-slate-500">No events yet. Press Play.</div>
            ) : (
              logs.map((entry, idx) => (
                <div key={idx} className="grid grid-cols-[62px_1fr] gap-2.5 border-b border-[#26265e]/60 py-1.5 last:border-b-0">
                  <span className="text-slate-500">t+{entry.time}ms</span>
                  <span className={logColor[entry.type]}>{entry.text}</span>
                </div>
              ))
            )}
          </div>
        </div>

        <p className="mt-4 border-l-[3px] border-[#ecb159] pl-2.5 text-[11.5px] leading-relaxed text-slate-400">
          <strong>Honest framing:</strong> this simulator visualizes the MVVM wiring present at <code>main @ bbf46e3</code>. The <code>Client.WPF</code> shell is an active prototype; <code>Client.Domain</code>, <code>Client.API</code>, <code>Client.DTC</code>, and <code>Client.Solutions</code> are empty <code>net6.0</code> stubs with no <code>&lt;ProjectReference&gt;</code> from <code>Client.WPF</code>. No ECU parsing, persistence, HTTP, or auth logic exists yet.
        </p>
      </div>
    </div>
  );
}
