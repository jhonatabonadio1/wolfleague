import { Plus, RotateCcw, Search, TriangleAlert, Undo2, X } from "lucide-react";
import { type ReactNode, useEffect, useMemo, useState } from "react";
import { Link, useSearchParams } from "react-router-dom";
import { toast } from "sonner";
import { AccountNumber, Empty, ErrorNote, ItemArt, Loading, PageHeader, PlayerName, Stat } from "@/components/common";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Card, CardBody, CardHeader } from "@/components/ui/card";
import { Input } from "@/components/ui/input";
import { Field } from "@/components/ui/label";
import { Select } from "@/components/ui/select";
import { Table, Td, Th, Tr } from "@/components/ui/table";
import { Tabs, TabsList, TabsTrigger } from "@/components/ui/tabs";
import { api, messageOf } from "@/lib/api";
import { kindNames, n, short, when } from "@/lib/format";
import { useContent, useLoot, useRefresh } from "@/lib/queries";
import { useSession } from "@/lib/session";
import type { CatalogItem, LootConfig, LootEntry, LootOpening, LootPanel } from "@/lib/types";
import { cn } from "@/lib/utils";
import { GiftTab } from "./LootGift";

/**
 * As caixas de recompensa: as chances, os valores, os itens que podem sair e
 * o que saiu de verdade. O sorteio é do servidor (LootRules, em
 * servidor/Alcateia.Dominio/Loja/Loot.cs); esta tela só regula a tabela
 * (a configuração "caixas") e mostra as contas dela ao vivo.
 *
 * As partes: Lootboxes (carrega) → Editor (o formulário e a barra de salvar)
 * → Chances, Values, Items e Results (uma por bloco da tela).
 */

const TIERS = [0, 1, 2, 3, 4];
const EPIC = 3;
const LEGENDARY = 4;

// Aqui a raridade é do item ("item raro", "item épico"), no masculino; o
// format.ts tem os nomes no feminino, de "raridade".
const tierNames = ["Comum", "Incomum", "Raro", "Épico", "Lendário"];

// As sete fatias do sorteio, na ordem em que o servidor manda as chances.
// Cash e XP não têm raridade: ficam neutros, e o XP é hachurado para não
// depender só de um tom de cinza para se separar do Cash e do comum.
const slices = [
	{ label: "Cash", fill: "var(--chart-neutral)" },
	{ label: "XP", fill: "repeating-linear-gradient(135deg, var(--chart-neutral) 0 3px, var(--surface-3) 3px 6px)" },
	...tierNames.map((name, tier) => ({ label: `Item ${name.toLowerCase()}`, fill: `var(--rarity-${tier})` })),
];

const periods = [7, 30, 90].map((days) => ({ value: String(days), label: `Últimos ${days} dias` }));
const dayChoices = [1, 3, 7, 15, 30, 90, 0];
const tabs = ["chances", "itens", "brinde", "saiu"];

/**
 * O formulário guarda os números como texto: é o que deixa apagar o campo e
 * digitar "1,7" sem o valor pular. Vira número só na conta e na hora de gravar.
 */
interface Draft {
	perLevel: string;
	signup: string;
	/** Os sete pesos, na ordem das fatias: Cash, XP, comum … lendário. */
	weights: string[];
	cash: [string, string];
	xp: [string, string];
	compensation: string[];
	days: number[];
	/** [épico, lendário]. */
	pity: [string, string];
	items: LootEntry[] | null;
}

const toDraft = (c: LootConfig): Draft => ({
	perLevel: String(c.perLevel),
	signup: String(c.signup),
	weights: [c.weights.cash, c.weights.xp, ...c.weights.rarity].map(String),
	cash: [String(c.cash[0]), String(c.cash[1])],
	xp: [String(c.xp[0]), String(c.xp[1])],
	compensation: c.compensation.map(String),
	days: [...c.days],
	pity: [String(c.pity.epic), String(c.pity.legendary)],
	items: c.items ? c.items.map((entry) => ({ id: entry.id, days: entry.days })) : null,
});

const num = (text: string) => (text.trim() === "" ? Number.NaN : Number(text.replace(",", ".")));
const int = (text: string) => Math.round(num(text));
/** Para as contas ao vivo: campo vazio ou torto conta zero. */
const safe = (value: number) => (Number.isFinite(value) && value > 0 ? value : 0);
const sum = (values: number[]) => values.reduce((total, value) => total + value, 0);

/** O corpo que vai para PUT /settings/caixas. Campo vazio vira NaN — e `problemsOf` não deixa gravar. */
function toConfig(d: Draft): LootConfig {
	const weights = d.weights.map(num);
	return {
		perLevel: int(d.perLevel),
		signup: int(d.signup),
		weights: { cash: weights[0], xp: weights[1], rarity: weights.slice(2) },
		cash: [int(d.cash[0]), int(d.cash[1])],
		xp: [int(d.xp[0]), int(d.xp[1])],
		compensation: d.compensation.map(int),
		days: d.days,
		pity: { epic: int(d.pity[0]), legendary: int(d.pity[1]) },
		items: d.items,
	};
}

/** O óbvio, conferido antes de mandar. Quem manda é o servidor (LootRules.Check). */
function problemsOf(c: LootConfig) {
	const all = [c.perLevel, c.signup, c.weights.cash, c.weights.xp, ...c.weights.rarity, ...c.cash, ...c.xp, ...c.compensation, c.pity.epic, c.pity.legendary];
	if (all.some((value) => !Number.isFinite(value) || value < 0)) return ["Há campo vazio ou negativo: todo número vai de zero para cima."];
	const problems: string[] = [];
	if (c.weights.cash + c.weights.xp + sum(c.weights.rarity) <= 0) problems.push("Pelo menos um prêmio precisa de peso.");
	if (c.cash[1] < c.cash[0]) problems.push("O Cash máximo está menor que o mínimo.");
	if (c.xp[1] < c.xp[0]) problems.push("O XP máximo está menor que o mínimo.");
	if (c.perLevel > 10 || c.signup > 10) problems.push("De 0 a 10 caixas por nível e no cadastro.");
	return problems;
}

/** A chance de cada fatia, de 0 a 1: o peso sobre a soma dos pesos. */
function chancesOf(c: LootConfig) {
	const weights = [c.weights.cash, c.weights.xp, ...c.weights.rarity].map(safe);
	const total = sum(weights);
	return weights.map((weight) => (total > 0 ? weight / total : 0));
}

/**
 * De quantas em quantas caixas sai o prêmio, em média, com a garantia: com
 * chance p por caixa e garantia na caixa N, a espera média é (1 − (1 − p)^N) / p.
 * Sem garantia (N = 0) é 1/p; sem chance, é a própria garantia.
 */
function everyBoxes(p: number, pity: number) {
	if (pity <= 0) return p > 0 ? 1 / p : Number.POSITIVE_INFINITY;
	if (p <= 0) return pity;
	return (1 - (1 - p) ** pity) / p;
}

/** O valor sorteado é puxado para baixo (mín + (máx − mín)·u³): a média fica a um quarto da faixa. */
const meanOf = ([min, max]: [number, number]) => safe(min) + Math.max(0, safe(max) - safe(min)) / 4;

const percent = (digits: number) => new Intl.NumberFormat("pt-BR", { style: "percent", maximumFractionDigits: digits });
const percents = [percent(1), percent(2), percent(3)];
/** A chance em %, com mais casas quanto menor ela é: 0,3% não pode virar 0%. */
const pct = (p: number) => percents[p === 0 || p >= 0.1 ? 0 : p >= 0.001 ? 1 : 2].format(p);

const decimal = new Intl.NumberFormat("pt-BR", { maximumFractionDigits: 1 });
/** Uma quantidade de caixas: "2,4", "333". */
const boxes = (value: number) => (value < 10 ? decimal.format(value) : n(Math.round(value)));
const oneIn = (p: number) => (p > 0 ? `1 em ${boxes(1 / p)} caixas` : "nunca");
const daysLabel = (days: number) => (days === 0 ? "Para sempre" : days === 1 ? "1 dia" : `${n(days)} dias`);

/** As opções de prazo; um prazo gravado fora delas (5 dias, pelo banco) entra na lista para não sumir. */
function dayOptions(current: number) {
	const all = dayChoices.includes(current) ? dayChoices : [...dayChoices, current].sort((a, b) => (a === 0 ? 1 : b === 0 ? -1 : a - b));
	return all.map((days) => ({ value: String(days), label: daysLabel(days) }));
}

/** Um item do sorteio como a tela mostra. */
interface PoolRow {
	id: string;
	days: number;
	tier: number;
	item?: CatalogItem;
	/** Sai de verdade: existe no catálogo, está ligado, não é de série nem é a própria caixa. */
	live: boolean;
}

const tierOf = (rarity: number) => Math.min(LEGENDARY, Math.max(0, rarity));
const canDrop = (item: CatalogItem | undefined, boxId: string): item is CatalogItem => !!item && item.enabled && !item.starter && item.id !== boxId && item.id !== "caixa_brinde";
/** A loja só vende o item para sempre (as fotos de perfil): no automático ele sai para sempre. */
const onlyForever = (item: CatalogItem) => item.prices.length === 5 && item.prices.slice(0, 4).every((price) => price < 0);

/**
 * O sorteio automático, com os prazos que estão no formulário. Quem diz o
 * que entra é o servidor (`autoPool`, de LootRules.Pool: o que a loja vende
 * de arma, granada, melhoria de lobo, personagem e foto) — a regra não é
 * repetida aqui, para as duas nunca divergirem.
 */
function automaticRows(loot: LootPanel, byId: Map<string, CatalogItem>, days: number[]): PoolRow[] {
	return (loot.autoPool ?? loot.pool).map((c) => {
		const item = byId.get(c.id);
		return { id: c.id, item, tier: tierOf(c.rarity), days: item ? (onlyForever(item) ? 0 : days[tierOf(c.rarity)]) : c.days, live: true };
	});
}

const listRows = (items: LootEntry[], byId: Map<string, CatalogItem>, boxId: string): PoolRow[] =>
	items.map((entry) => {
		const item = byId.get(entry.id);
		return { id: entry.id, item, tier: tierOf(item?.rarity ?? 0), days: entry.days, live: canDrop(item, boxId) };
	});

/** A raridade com cor e nome — nunca só a cor. */
function TierName({ tier }: { tier: number }) {
	return (
		<span className="inline-flex items-center gap-1.5">
			<span className="size-2 shrink-0 rotate-45" style={{ background: `var(--rarity-${tier})` }} />
			{tierNames[tier]}
		</span>
	);
}

/** Um aviso que não impede de salvar. */
function Warn({ children }: { children: ReactNode }) {
	return (
		<p className="flex items-start gap-2 rounded-md bg-warn-soft px-3 py-2 text-[13px] text-ink-2">
			<TriangleAlert className="mt-0.5 size-3.5 shrink-0 text-warn" />
			<span>{children}</span>
		</p>
	);
}

function Num({ value, onChange, label, disabled, decimals, max }: { value: string; onChange: (value: string) => void; label?: string; disabled?: boolean; decimals?: boolean; max?: number }) {
	return (
		<Input
			type="number"
			inputMode={decimals ? "decimal" : "numeric"}
			min={0}
			max={max}
			step={decimals ? "any" : 1}
			value={value}
			onChange={(e) => onChange(e.target.value)}
			aria-label={label}
			disabled={disabled}
			className="num"
		/>
	);
}

export function Lootboxes() {
	const [days, setDays] = useState(30);
	const loot = useLoot(days);
	const content = useContent();

	// Só troca a tela pelo erro quando não há nada para mostrar: uma renovação
	// que falha no fundo não pode derrubar um formulário com mudanças por salvar.
	if (!loot.data) return loot.isError ? <ErrorNote error={loot.error} retry={() => void loot.refetch()} /> : <Loading />;
	if (!content.data) return content.isError ? <ErrorNote error={content.error} retry={() => void content.refetch()} /> : <Loading />;

	return <Editor loot={loot.data} catalog={content.data.catalog} days={days} onDays={setDays} waiting={loot.isPlaceholderData} />;
}

function Editor({ loot, catalog, days, onDays, waiting }: { loot: LootPanel; catalog: CatalogItem[]; days: number; onDays: (days: number) => void; waiting: boolean }) {
	const { can } = useSession();
	const refresh = useRefresh();
	const canEdit = can("content");
	const [draft, setDraft] = useState(() => toDraft(loot.config));
	// A aba mora no endereço (?aba=itens): dá para mandar o link de "O que saiu" para alguém.
	const [params, setParams] = useSearchParams();
	const tab = tabs.find((t) => t === params.get("aba")) ?? tabs[0];
	const [saving, setSaving] = useState(false);
	const [failure, setFailure] = useState("");
	// Depois de salvar, o formulário volta a ser o que o servidor guardou (ele
	// arredonda e limpa). Fora disso a resposta do servidor nunca passa por cima
	// do que está sendo digitado — nem quando a lista se renova sozinha.
	const [resync, setResync] = useState(false);
	// A lista de antes de voltar ao automático: um clique errado na chave não a apaga.
	const [stash, setStash] = useState<LootEntry[] | null>(null);

	useEffect(() => {
		if (!resync) return;
		setDraft(toDraft(loot.config));
		setResync(false);
	}, [resync, loot.config]);

	const config = toConfig(draft);
	const sent = JSON.stringify(config);
	const saved = useMemo(() => JSON.stringify(toConfig(toDraft(loot.config))), [loot.config]);
	const factory = useMemo(() => JSON.stringify(toConfig(toDraft(loot.defaults))), [loot.defaults]);
	const dirty = sent !== saved;
	const problems = problemsOf(config);
	const chances = chancesOf(config);

	const byId = useMemo(() => new Map(catalog.map((item) => [item.id, item])), [catalog]);
	const rows = draft.items === null ? automaticRows(loot, byId, draft.days) : listRows(draft.items, byId, loot.boxId);
	const liveCount = rows.filter((row) => row.live).length;
	const emptyTiers = TIERS.filter((tier) => !rows.some((row) => row.live && row.tier === tier));

	const opened = sum(loot.counts.map((c) => c.count));
	const withItem = sum(loot.counts.filter((c) => c.kind === "item").map((c) => c.count));
	// O Cash que saiu das caixas: o prêmio em Cash e o que os itens repetidos viraram.
	const cashOut = sum(loot.counts.filter((c) => c.kind !== "xp").map((c) => c.amount));
	const xpOut = sum(loot.counts.filter((c) => c.kind === "xp").map((c) => c.amount));

	function update(patch: Partial<Draft>) {
		setDraft((current) => ({ ...current, ...patch }));
		setFailure("");
	}

	function load(c: LootConfig) {
		setDraft(toDraft(c));
		setStash(null);
		setFailure("");
	}

	/** Do automático para a lista, ela começa com o que pode sair agora; da lista para o automático, a lista fica guardada. */
	function setList(list: boolean) {
		if (list === (draft.items !== null)) return;
		if (list) update({ items: stash ?? rows.map((row) => ({ id: row.id, days: row.days })) });
		else {
			setStash(draft.items);
			update({ items: null });
		}
	}

	async function save() {
		setSaving(true);
		setFailure("");
		try {
			await api.put("/settings/caixas", config);
			toast.success("Caixas salvas. Já vale para a próxima caixa aberta.");
			// O conteúdo também guarda as configurações: fica velho junto.
			await refresh("loot", "content");
			setStash(null);
			setResync(true);
		} catch (e) {
			// O servidor diz o que há de errado em português (item de série no sorteio, pesos zerados…).
			setFailure(messageOf(e));
			toast.error(messageOf(e));
		} finally {
			setSaving(false);
		}
	}

	return (
		<>
			<PageHeader
				title="Caixas"
				description="A caixa de recompensa: o jogador ganha uma ao criar a conta e a cada nível, abre no jogo e sai Cash, XP ou um item. O sorteio é do servidor; aqui se regulam as chances, os valores e o que pode sair."
			>
				<div className="w-48">
					{/* O período pedido; os números de baixo dizem o período que já chegou (`loot.days`). */}
					<Select value={String(days)} onChange={(value) => onDays(Number(value))} label="Período dos números" options={periods} />
				</div>
			</PageHeader>

			<Card className={cn("mb-4 grid grid-cols-2 divide-line lg:grid-cols-4 lg:divide-x", waiting && "opacity-60")}>
				<Stat label="Esperando para abrir" value={n(loot.waiting)} note="caixas nos inventários, agora" />
				<Stat label={`Abertas em ${loot.days} dias`} value={n(opened)} note={opened > 0 ? `${n(withItem)} com item (${pct(withItem / opened)})` : "nenhuma caixa aberta no período"} />
				<Stat label="Cash distribuído" value={short(cashOut)} note={opened > 0 ? `média de ${n(Math.round(cashOut / opened))} por caixa` : "no período"} />
				<Stat label="XP distribuído" value={short(xpOut)} note={opened > 0 ? `média de ${n(Math.round(xpOut / opened))} por caixa` : "no período"} />
			</Card>

			{!canEdit && <p className="mb-3 text-[13px] text-ink-3">Você está só olhando: mudar a caixa pede a permissão de editar o conteúdo do jogo.</p>}

			<Tabs value={tab} onValueChange={(value) => setParams(value === tabs[0] ? {} : { aba: value }, { replace: true })}>
				<TabsList>
					<TabsTrigger value="chances">Chances e valores</TabsTrigger>
					<TabsTrigger value="itens">Itens do sorteio ({n(liveCount)})</TabsTrigger>
					<TabsTrigger value="brinde">Brinde ao abrir o jogo{loot.config.gift?.on ? " (ligado)" : ""}</TabsTrigger>
					<TabsTrigger value="saiu">O que saiu</TabsTrigger>
				</TabsList>
			</Tabs>

			<div className="mt-4">
				{tab === "chances" && (
					<div className="grid items-start gap-4 xl:grid-cols-2">
						<Chances draft={draft} chances={chances} canEdit={canEdit} update={update} />
						<Values draft={draft} config={config} chances={chances} emptyTiers={emptyTiers} canEdit={canEdit} update={update} />
					</div>
				)}
				{tab === "itens" && (
					<Items
						rows={rows}
						list={draft.items !== null}
						chances={chances}
						compensation={config.compensation}
						canEdit={canEdit}
						candidates={draft.items === null ? [] : catalog.filter((item) => canDrop(item, loot.boxId) && !draft.items?.some((entry) => entry.id === item.id))}
						onList={setList}
						onDays={(id, itemDays) => update({ items: draft.items?.map((entry) => (entry.id === id ? { ...entry, days: itemDays } : entry)) ?? null })}
						onRemove={(id) => update({ items: draft.items?.filter((entry) => entry.id !== id) ?? null })}
						// O item entra com o prazo padrão da raridade dele; consumível não tem prazo (soma um uso).
						onAdd={(item) => update({ items: [...(draft.items ?? []), { id: item.id, days: item.consumable || onlyForever(item) ? 0 : draft.days[tierOf(item.rarity)] }] })}
					/>
				)}
				{tab === "brinde" && <GiftTab loot={loot} catalog={catalog} canEdit={canEdit} />}
				{tab === "saiu" && <Results loot={loot} byId={byId} opened={opened} waiting={waiting} />}
			</div>

			{canEdit && (
				<div className="sticky bottom-0 z-10 -mx-4 mt-6 flex flex-wrap items-center justify-between gap-x-4 gap-y-2 border-t border-line bg-bg/95 px-4 py-3 backdrop-blur lg:-mx-6 lg:px-6">
					<div className="min-w-0 text-[13px]" aria-live="polite">
						{failure ? (
							<p className="text-danger">{failure}</p>
						) : problems.length > 0 ? (
							<p className="text-warn">{problems[0]}</p>
						) : dirty ? (
							<p className="text-ink-2">Há mudanças por salvar. Enquanto não salvar, o jogo segue com a tabela de antes.</p>
						) : (
							<p className="text-ink-3">Tudo salvo. O que mudar aqui vale a partir da próxima caixa aberta, e vai para a auditoria.</p>
						)}
					</div>
					<div className="flex flex-wrap items-center gap-2">
						<Button variant="ghost" disabled={saving || sent === factory} onClick={() => load(loot.defaults)} title="Carrega os valores de fábrica no formulário. Só grava quando você salvar.">
							<RotateCcw />
							Restaurar o padrão
						</Button>
						{dirty && (
							<Button variant="ghost" disabled={saving} onClick={() => load(loot.config)}>
								<Undo2 />
								Desfazer
							</Button>
						)}
						<Button variant="primary" disabled={!dirty || saving || problems.length > 0} onClick={() => void save()}>
							{saving ? "Salvando…" : "Salvar"}
						</Button>
					</div>
				</div>
			)}
		</>
	);
}

/** O intervalo médio do prêmio com a garantia, em palavras. */
function Effective({ what, p, pity }: { what: string; p: number; pity: number }) {
	const every = everyBoxes(p, pity);
	if (!Number.isFinite(every)) return <li>Sem peso e sem garantia, {what} não sai nunca.</li>;
	return (
		<li>
			Na prática, 1 {what} a cada <span className="num font-semibold text-ink">~{boxes(every)} caixas</span> ({pct(1 / every)} por caixa)
			{pity > 0 && p > 0 && <>; só na sorte seria 1 a cada {boxes(1 / p)}</>}.
		</li>
	);
}

function Chances({ draft, chances, canEdit, update }: { draft: Draft; chances: number[]; canEdit: boolean; update: (patch: Partial<Draft>) => void }) {
	const epicOrBetter = chances[EPIC + 2] + chances[LEGENDARY + 2];
	const simple = chances[0] + chances[1] + chances[2] + chances[3];
	const hasWeight = sum(chances) > 0;

	return (
		<Card>
			<CardHeader title="Chances" description="Cada prêmio tem um peso, e a chance dele é o peso sobre a soma de todos: não precisam somar 100. Peso zero tira o prêmio do sorteio." />
			<CardBody className="flex flex-col gap-4">
				<div
					className="flex h-4 gap-0.5 overflow-hidden rounded-sm bg-surface-3"
					role="img"
					aria-label={`As chances: ${slices.map((slice, i) => `${slice.label} ${pct(chances[i])}`).join(", ")}`}
				>
					{slices.map((slice, i) => chances[i] > 0 && <div key={slice.label} title={`${slice.label}: ${pct(chances[i])}`} style={{ flexGrow: chances[i], flexBasis: 0, minWidth: 3, background: slice.fill }} />)}
				</div>

				<div className="grid grid-cols-[minmax(0,1fr)_84px_60px] items-center gap-x-3 gap-y-2 sm:grid-cols-[minmax(0,1fr)_92px_64px_minmax(110px,auto)]">
					<span className="text-xs text-ink-3">Prêmio</span>
					<span className="text-xs text-ink-3">Peso</span>
					<span className="text-right text-xs text-ink-3">Chance</span>
					<span className="hidden text-right text-xs text-ink-3 sm:block">Frequência</span>
					{slices.map((slice, i) => (
						<div key={slice.label} className="contents">
							<span className="flex min-w-0 items-center gap-2">
								<span className={cn("size-2.5 shrink-0", i >= 2 ? "rotate-45" : "rounded-[2px]")} style={{ background: slice.fill }} />
								<span className="truncate">{slice.label}</span>
							</span>
							<Num value={draft.weights[i]} onChange={(value) => update({ weights: draft.weights.map((weight, k) => (k === i ? value : weight)) })} label={`Peso de ${slice.label}`} disabled={!canEdit} decimals />
							<span className="num text-right font-semibold">{pct(chances[i])}</span>
							<span className="num hidden text-right text-[13px] text-ink-3 sm:block">{oneIn(chances[i])}</span>
						</div>
					))}
				</div>

				{epicOrBetter > 0.05 && <Warn>Épico e lendário somam {pct(epicOrBetter)}: acima de 5% o prêmio raro fica fácil demais.</Warn>}
				{hasWeight && simple < 0.6 && <Warn>Cash, XP, comum e incomum somam {pct(simple)}: abaixo de 60% o prêmio simples deixa de ser o normal da caixa.</Warn>}

				<div className="border-t border-line pt-3">
					<h3 className="display text-[14px]">Garantia</h3>
					<p className="mt-0.5 mb-3 text-[13px] text-ink-3">
						A sorte decide quando, não se: a caixa deste número sem épico nem lendário é um épico ou melhor, e a deste número sem lendário é lendária. Zero desliga.
					</p>
					<div className="grid grid-cols-2 gap-3">
						<Field label="Épico garantido na caixa nº">
							<Num value={draft.pity[0]} onChange={(value) => update({ pity: [value, draft.pity[1]] })} disabled={!canEdit} max={10000} />
						</Field>
						<Field label="Lendário garantido na caixa nº">
							<Num value={draft.pity[1]} onChange={(value) => update({ pity: [draft.pity[0], value] })} disabled={!canEdit} max={10000} />
						</Field>
					</div>
					<ul className="mt-3 flex flex-col gap-1 text-[13px] text-ink-2">
						<Effective what="épico ou melhor" p={epicOrBetter} pity={safe(int(draft.pity[0]))} />
						<Effective what="lendário" p={chances[LEGENDARY + 2]} pity={safe(int(draft.pity[1]))} />
					</ul>
				</div>
			</CardBody>
		</Card>
	);
}

function Values({
	draft,
	config,
	chances,
	emptyTiers,
	canEdit,
	update,
}: {
	draft: Draft;
	config: LootConfig;
	chances: number[];
	emptyTiers: number[];
	canEdit: boolean;
	update: (patch: Partial<Draft>) => void;
}) {
	const cashMean = meanOf(config.cash);
	const xpMean = meanOf(config.xp);
	// O que a caixa rende em Cash, em média: o prêmio em Cash e o Cash das
	// raridades que não têm nenhum item para sair.
	const cashPerBox = chances[0] * cashMean + sum(emptyTiers.map((tier) => chances[tier + 2] * safe(config.compensation[tier])));

	return (
		<Card>
			<CardHeader title="Valores" description="Quanto vale cada prêmio. O Cash e o XP sorteados são puxados para baixo: o valor alto é raro, e a média fica a um quarto do caminho entre o mínimo e o máximo." />
			<CardBody className="flex flex-col gap-4">
				<div className="grid grid-cols-2 gap-3 sm:grid-cols-4">
					<Field label="Cash mínimo">
						<Num value={draft.cash[0]} onChange={(value) => update({ cash: [value, draft.cash[1]] })} disabled={!canEdit} />
					</Field>
					<Field label="Cash máximo" hint={`média de ${n(Math.round(cashMean))} Cash`}>
						<Num value={draft.cash[1]} onChange={(value) => update({ cash: [draft.cash[0], value] })} disabled={!canEdit} />
					</Field>
					<Field label="XP mínimo">
						<Num value={draft.xp[0]} onChange={(value) => update({ xp: [value, draft.xp[1]] })} disabled={!canEdit} />
					</Field>
					<Field label="XP máximo" hint={`média de ${n(Math.round(xpMean))} XP`}>
						<Num value={draft.xp[1]} onChange={(value) => update({ xp: [draft.xp[0], value] })} disabled={!canEdit} />
					</Field>
				</div>

				<fieldset>
					<legend className="mb-1.5 text-[13px] font-medium text-ink-2">Por raridade do item</legend>
					<div className="grid grid-cols-[minmax(0,1fr)_minmax(0,1fr)_minmax(0,1fr)] items-center gap-x-3 gap-y-2">
						<span className="text-xs text-ink-3">Raridade</span>
						<span className="text-xs text-ink-3">Cash do item repetido</span>
						<span className="text-xs text-ink-3">Prazo padrão</span>
						{TIERS.map((tier) => (
							<div key={tier} className="contents">
								<TierName tier={tier} />
								<Num
									value={draft.compensation[tier]}
									onChange={(value) => update({ compensation: draft.compensation.map((c, k) => (k === tier ? value : c)) })}
									label={`Cash do item ${tierNames[tier].toLowerCase()} repetido`}
									disabled={!canEdit}
								/>
								<Select
									value={String(draft.days[tier])}
									onChange={(value) => update({ days: draft.days.map((d, k) => (k === tier ? Number(value) : d)) })}
									options={dayOptions(draft.days[tier])}
									label={`Prazo do item ${tierNames[tier].toLowerCase()}`}
									disabled={!canEdit}
								/>
							</div>
						))}
					</div>
					<p className="mt-1.5 text-xs text-ink-3">
						O Cash é o que o jogador leva no lugar do item quando já tem aquele item para sempre — e quando não há item daquela raridade no sorteio. O prazo é por quanto tempo vem o item no sorteio automático; na lista escolhida, cada item tem o seu.
					</p>
				</fieldset>

				<div className="grid grid-cols-2 gap-3">
					<Field label="Caixas a cada nível" hint="De 0 a 10.">
						<Num value={draft.perLevel} onChange={(perLevel) => update({ perLevel })} disabled={!canEdit} max={10} />
					</Field>
					<Field label="Caixas ao criar a conta" hint="De 0 a 10.">
						<Num value={draft.signup} onChange={(signup) => update({ signup })} disabled={!canEdit} max={10} />
					</Field>
				</div>

				<div className="rounded-md border border-line bg-surface-2/60 px-3 py-2.5">
					<p className="text-[13px] text-ink-3">Cash médio por caixa (estimado)</p>
					<p className="display num mt-0.5 text-[22px] leading-tight">~{n(Math.round(cashPerBox))} Cash</p>
					<p className="mt-1 text-xs text-ink-3">
						{pct(chances[0])} de chance de Cash × a média de {n(Math.round(cashMean))}
						{emptyTiers.length > 0 && <>, mais o Cash das raridades sem item no sorteio ({emptyTiers.map((tier) => tierNames[tier].toLowerCase()).join(", ")})</>}. Não conta o item repetido nem a garantia.
					</p>
				</div>
			</CardBody>
		</Card>
	);
}

function ItemRow({ row, editable, onDays, onRemove }: { row: PoolRow; editable: boolean; onDays: (days: number) => void; onRemove: () => void }) {
	const item = row.item;
	const name = item?.name ?? row.id;
	return (
		<li className="flex items-center gap-3 rounded-md border border-line bg-surface-2/40 p-2">
			{/* O nome fica ao lado: dentro de uma arte deste tamanho ele não cabe. */}
			<ItemArt image={item?.image ?? ""} name="" rarity={row.tier} dim={!row.live} className="h-11 w-[72px] shrink-0 rounded-sm" />
			<div className="min-w-0 flex-1">
				<p className="truncate font-medium">{name}</p>
				{item && (
					<p className="truncate text-xs text-ink-3">
						{item.type || kindNames[item.kind] || item.kind}
						{item.minRank > 0 && ` · patente ${item.minRank} para cima`}
					</p>
				)}
				{!row.live && <Badge tone="warn">{!item ? "Não existe no catálogo" : item.starter ? "Vem com a conta: não entra" : !item.enabled ? "Desligado: não sai" : "É a própria caixa"}</Badge>}
			</div>
			{item?.consumable ? (
				<span className="shrink-0 text-[13px] text-ink-3">1 uso</span>
			) : editable ? (
				<Select value={String(row.days)} onChange={(value) => onDays(Number(value))} options={dayOptions(row.days)} label={`Prazo de ${name}`} className="w-[124px] shrink-0 px-2" />
			) : (
				<span className="shrink-0 text-[13px] text-ink-2">{daysLabel(row.days)}</span>
			)}
			{editable && (
				<Button size="icon" variant="ghost" onClick={onRemove} aria-label={`Tirar ${name} do sorteio`}>
					<X />
				</Button>
			)}
		</li>
	);
}

/** A busca que põe um item do catálogo na lista. */
function AddItem({ candidates, onAdd }: { candidates: CatalogItem[]; onAdd: (item: CatalogItem) => void }) {
	const [query, setQuery] = useState("");
	const [open, setOpen] = useState(false);
	const q = query.trim().toLowerCase();
	const found = q === "" ? candidates : candidates.filter((item) => item.name.toLowerCase().includes(q) || item.id.includes(q));
	// Uma lista longa não ajuda a achar: mostra o começo e pede a busca.
	const shown = found.slice(0, 40);

	return (
		<div className="rounded-md border border-line bg-surface-2/40 p-3">
			<div className="flex flex-wrap items-center gap-3">
				<div className="relative w-full max-w-sm">
					<Search className="pointer-events-none absolute top-1/2 left-3 size-4 -translate-y-1/2 text-ink-3" />
					<Input
						value={query}
						onChange={(e) => {
							setQuery(e.target.value);
							setOpen(true);
						}}
						onFocus={() => setOpen(true)}
						placeholder="Adicionar item: procure pelo nome"
						aria-label="Procurar item para adicionar ao sorteio"
						className="pl-9"
					/>
				</div>
				<p className="text-[13px] text-ink-3">
					{candidates.length === 0 ? "Tudo o que pode sair já está na lista." : `${n(candidates.length)} ${candidates.length === 1 ? "item fora da lista" : "itens fora da lista"}. Item de série, desligado e a própria caixa não entram.`}
				</p>
				{open && (
					<Button size="sm" variant="ghost" className="ml-auto" onClick={() => setOpen(false)}>
						Fechar
					</Button>
				)}
			</div>
			{open && candidates.length > 0 && (
				<ul className="scroll-thin mt-3 grid max-h-64 gap-1 overflow-y-auto md:grid-cols-2">
					{shown.map((item) => (
						<li key={item.id}>
							<button type="button" onClick={() => onAdd(item)} className="flex w-full items-center gap-3 rounded-md p-1.5 text-left hover:bg-surface-3" aria-label={`Adicionar ${item.name} ao sorteio`}>
								<ItemArt image={item.image} name="" rarity={tierOf(item.rarity)} className="h-9 w-[60px] shrink-0 rounded-sm" />
								<span className="min-w-0 flex-1">
									<span className="block truncate font-medium">{item.name}</span>
									<span className="flex items-center gap-2 text-xs text-ink-3">
										<TierName tier={tierOf(item.rarity)} />
										<span className="truncate">{item.type || kindNames[item.kind] || item.kind}</span>
									</span>
								</span>
								<Plus className="size-4 shrink-0 text-ink-3" />
							</button>
						</li>
					))}
					{found.length === 0 && <li className="px-2 py-3 text-[13px] text-ink-3">Nenhum item com esse nome fora da lista.</li>}
					{found.length > shown.length && <li className="px-2 py-2 text-[13px] text-ink-3">E mais {n(found.length - shown.length)}: escreva o nome para achar.</li>}
				</ul>
			)}
		</div>
	);
}

function Items({
	rows,
	list,
	chances,
	compensation,
	canEdit,
	candidates,
	onList,
	onDays,
	onRemove,
	onAdd,
}: {
	rows: PoolRow[];
	list: boolean;
	chances: number[];
	compensation: number[];
	canEdit: boolean;
	candidates: CatalogItem[];
	onList: (list: boolean) => void;
	onDays: (id: string, days: number) => void;
	onRemove: (id: string) => void;
	onAdd: (item: CatalogItem) => void;
}) {
	const modes = [
		{ list: false, label: "Automático (tudo o que a loja vende)" },
		{ list: true, label: "Lista escolhida" },
	];

	return (
		<Card>
			<CardHeader title="Itens do sorteio" description="O que pode sair quando a caixa dá um item. A raridade é sorteada primeiro, pelas chances; depois, um item dela — de preferência um que o jogador ainda não tem para sempre, e só os que a patente dele já usa." />
			<CardBody className="flex flex-col gap-4">
				<div className="flex flex-wrap gap-1" role="group" aria-label="De onde vêm os itens do sorteio">
					{modes.map((mode) => (
						<button
							key={mode.label}
							type="button"
							onClick={() => onList(mode.list)}
							disabled={!canEdit}
							aria-pressed={list === mode.list}
							className={cn("rounded-md border border-transparent px-3 py-1.5 text-ink-2 hover:bg-surface-2 disabled:pointer-events-none", list === mode.list && "border-line-strong bg-surface-3 text-ink")}
						>
							{mode.label}
						</button>
					))}
				</div>

				<p className="max-w-[86ch] text-[13px] text-ink-3">
					{list
						? "Só sai o que está nesta lista, cada item pelo prazo marcado nele. A raridade é a do item no catálogo: para mudá-la, mude lá."
						: "Entra sozinho tudo o que a loja vende e não é consumível — arma, granada, melhoria de lobo, foto e personagem —, pelo prazo padrão da raridade (em Chances e valores). O que a loja só vende para sempre sai para sempre. Item novo à venda entra sem ninguém mexer aqui; item desligado ou de série fica fora."}
				</p>

				{list && canEdit && <AddItem candidates={candidates} onAdd={onAdd} />}

				{TIERS.map((tier) => {
					const inTier = rows.filter((row) => row.tier === tier);
					const live = inTier.filter((row) => row.live).length;
					const chance = chances[tier + 2];
					return (
						<section key={tier}>
							<header className="mb-2 flex flex-wrap items-baseline gap-x-4 gap-y-0.5 border-b-2 pb-1.5" style={{ borderColor: `var(--rarity-${tier})` }}>
								<h3 className="display text-[14px]">
									<TierName tier={tier} />
								</h3>
								<span className="num text-[13px] text-ink-2">chance de {pct(chance)}</span>
								{live > 0 && (
									<span className="num text-[13px] text-ink-3">
										{n(live)} {live === 1 ? "item" : "itens"} · cada item: {pct(chance / live)}
									</span>
								)}
							</header>
							{live === 0 && (
								<Warn>
									Sem item: quem tirar esta raridade leva {n(safe(compensation[tier]))} de Cash{chance === 0 && " (hoje ela está com peso zero)"}.
								</Warn>
							)}
							{inTier.length > 0 && (
								<ul className={cn("grid gap-2 xl:grid-cols-2 2xl:grid-cols-3", live === 0 && "mt-2")}>
									{inTier.map((row) => (
										<ItemRow key={row.id} row={row} editable={list && canEdit} onDays={(days) => onDays(row.id, days)} onRemove={() => onRemove(row.id)} />
									))}
								</ul>
							)}
						</section>
					);
				})}
			</CardBody>
		</Card>
	);
}

/** O prêmio em palavras: "320 Cash", "SCAR-H · 15 dias", "AR-15 Ouro · repetido: virou 2.500 Cash". */
function prizeText(o: LootOpening, item: CatalogItem | undefined) {
	if (o.kind === "cash") return `${n(o.amount)} Cash`;
	if (o.kind === "xp") return `${n(o.amount)} XP`;
	const name = item?.name ?? o.itemId ?? "Item";
	if (o.duplicate) return `${name} · repetido: virou ${n(o.amount)} Cash`;
	if (item?.consumable) return `${name} · 1 uso`;
	return `${name} · ${daysLabel(o.days).toLowerCase()}`;
}

function Results({ loot, byId, opened, waiting }: { loot: LootPanel; byId: Map<string, CatalogItem>; opened: number; waiting: boolean }) {
	const countsOf = (kind: string, tier?: number) => loot.counts.filter((c) => c.kind === kind && (tier === undefined || tierOf(c.rarity) === tier));
	// A chance é a da tabela que está valendo (a salva): é com ela que estas caixas foram abertas.
	const lines = [
		{ slice: slices[0], expected: loot.chances[0] ?? 0, got: countsOf("cash"), unit: "Cash" },
		{ slice: slices[1], expected: loot.chances[1] ?? 0, got: countsOf("xp"), unit: "XP" },
		...TIERS.map((tier) => ({ slice: slices[tier + 2], expected: loot.chances[tier + 2] ?? 0, got: countsOf("item", tier), unit: "Cash em repetidos" })),
	];

	return (
		<div className={cn("grid items-start gap-4 xl:grid-cols-2", waiting && "opacity-60")}>
			<Card>
				<CardHeader title="Esperado e real" description={`O que a tabela promete e o que as ${n(opened)} caixas abertas nos últimos ${loot.days} dias deram.`} />
				{opened === 0 ? (
					<Empty title="Nenhuma caixa aberta no período">Quando os jogadores abrirem as primeiras, o que saiu aparece aqui ao lado da chance de cada prêmio.</Empty>
				) : (
					<>
						<Table>
							<thead>
								<tr>
									<Th>Prêmio</Th>
									<Th className="text-right">Chance</Th>
									<Th className="text-right">Saíram</Th>
									<Th className="text-right">Real</Th>
									<Th className="text-right">Entregue</Th>
								</tr>
							</thead>
							<tbody>
								{lines.map((line, i) => {
									const count = sum(line.got.map((c) => c.count));
									const amount = sum(line.got.map((c) => c.amount));
									return (
										<Tr key={line.slice.label}>
											<Td>
												<span className="flex items-center gap-2">
													<span className={cn("size-2.5 shrink-0", i >= 2 ? "rotate-45" : "rounded-[2px]")} style={{ background: line.slice.fill }} />
													{line.slice.label}
												</span>
											</Td>
											<Td className="text-right text-ink-2">{pct(line.expected)}</Td>
											<Td className="text-right">{n(count)}</Td>
											<Td className="text-right font-semibold">{pct(count / opened)}</Td>
											<Td className="text-right text-ink-2">{amount > 0 ? `${n(amount)} ${line.unit}` : "–"}</Td>
										</Tr>
									);
								})}
							</tbody>
						</Table>
						<p className="px-4 py-3 text-xs text-ink-3">
							A chance é a da tabela salva, sem a garantia: com ela, épico e lendário saem um pouco mais do que a chance diz. Raridade sem item no sorteio sai como Cash e conta na linha do Cash.
							{opened < 200 && " Com poucas caixas abertas, o real ainda balança bastante."}
						</p>
					</>
				)}
			</Card>

			<Card>
				<CardHeader title="Últimas aberturas" description="As caixas abertas mais recentes, em qualquer período." />
				{loot.recent.length === 0 ? (
					<Empty title="Ninguém abriu uma caixa ainda" />
				) : (
					<Table>
						<thead>
							<tr>
								<Th>Quando</Th>
								<Th>Conta</Th>
								<Th>Prêmio</Th>
							</tr>
						</thead>
						<tbody>
							{loot.recent.map((o) => (
								<Tr key={o.id}>
									<Td className="whitespace-nowrap text-ink-2">{when(o.at)}</Td>
									<Td className="whitespace-nowrap">
										<Link to={`/jogadores/${o.accountId}`} className="font-medium hover:underline">
											<PlayerName name={o.account} tag={o.accountTag} />
										</Link>{" "}
										<AccountNumber id={o.accountId} />
									</Td>
									<Td>
										<span className="flex flex-wrap items-center gap-2">
											<span className="size-2 shrink-0 rotate-45" style={{ background: `var(--rarity-${tierOf(o.rarity)})` }} title={tierNames[tierOf(o.rarity)]} />
											{prizeText(o, o.itemId ? byId.get(o.itemId) : undefined)}
											{o.pity && <Badge tone="accent">garantia</Badge>}
										</span>
									</Td>
								</Tr>
							))}
						</tbody>
					</Table>
				)}
			</Card>
		</div>
	);
}
