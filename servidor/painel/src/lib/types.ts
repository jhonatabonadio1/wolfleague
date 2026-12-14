/** O que o servidor manda, como ele manda (servidor/Alcateia.Servidor/Rotas/Admin*.cs). */

export type Permission = "view" | "moderate" | "content" | "economy" | "manage";

export interface Admin {
	id: number;
	name: string;
	role: string;
	totp: boolean;
	disabled: boolean;
	createdAt: string;
	lastLoginAt: string | null;
	lastIp: string;
}

export interface Me extends Admin {
	permissions: Permission[];
	mustEnableTotp: boolean;
	version: string;
}

export interface EventBucket {
	hour: string;
	info: number;
	warning: number;
	high: number;
	critical: number;
}

export interface SecuritySummary {
	byHour: EventBucket[];
	byKind: { kind: string; count: number }[];
	topIps: { ip: string; count: number; worst: number }[];
}

export interface Overview {
	online: number;
	rooms: number;
	roomsPlaying: number;
	fleet: { servers: number; slots: number; matches: number };
	accounts: number;
	newToday: number;
	activeDay: number;
	matchesToday: number;
	matches: number;
	presas: number;
	sangue: number;
	activeBans: number;
	ipBlocks: number;
	days: { day: string; accounts: number; matches: number }[];
	security: SecuritySummary;
	counters: { requests: number; refused: number; rateLimited: number; autoBlocks: number; events: number };
	version: string;
}

export interface PlayerRow {
	id: number;
	name: string;
	/** Os quatro números depois do nome (Nome#0042): a tag da conta, que não muda. */
	tag: number;
	xp: number;
	rank: number;
	/** O nível (1 a 3000), o XP em que ele começa e o do próximo (nulo no último): contados no servidor (RankRule). */
	level: number;
	levelXp: number;
	nextXp: number | null;
	presas: number;
	sangue: number;
	matches: number;
	createdAt: string;
	lastLoginAt: string | null;
	banned: boolean;
	bannedUntil: string | null;
	online: boolean;
}

export interface OwnedItem {
	id: string;
	acquiredAt: string;
	expiresAt: string | null;
	source: string;
	uses: number;
}

export interface LedgerLine {
	id: number;
	at: string;
	currency: string;
	amount: number;
	balance: number;
	reason: string;
	ref: string;
}

export interface Ban {
	id: number;
	accountId: number;
	account: string;
	accountTag: number;
	reason: string;
	createdAt: string;
	until: string | null;
	admin: string;
	liftedAt: string | null;
	liftedBy: string | null;
	active: boolean;
}

export interface SecurityEvent {
	id: number;
	at: string;
	kind: string;
	severity: number;
	ip: string;
	accountId: number | null;
	actor: string;
	path: string;
	detail: string;
	/** O nome e a tag de hoje da conta do evento; nulos sem conta (ou se ela não existe mais). */
	account: string | null;
	accountTag: number | null;
}

export interface MatchLine {
	map: string;
	winner: number;
	scoreBlue: number;
	scoreOrange: number;
	endedAt: string;
	team: number;
	kills: number;
	deaths: number;
	assists: number;
	mvp: boolean;
	xp: number;
	presas: number;
}

export interface PlayerFile {
	player: PlayerRow & { lastIp: string; banReason: string; stats: Record<string, number> };
	inventory: OwnedItem[];
	ledger: LedgerLine[];
	bans: Ban[];
	matches: MatchLine[];
	events: SecurityEvent[];
	sameIp: { id: number; name: string; tag: number }[];
}

export interface CatalogItem {
	id: string;
	name: string;
	type: string;
	kind: string;
	rarity: number;
	minRank: number;
	currency: string;
	prices: number[];
	starter: boolean;
	enabled: boolean;
	hot: boolean;
	consumable: boolean;
	team: number;
	image: string;
	sort: number;
	forSale: boolean;
	discount: number;
}

export interface GameMap {
	id: string;
	name: string;
	size: string;
	description: string;
	modes: string[];
	enabled: boolean;
	image: string;
	sort: number;
}

export interface Promotion {
	id: number;
	itemId: string;
	title: string;
	percent: number;
	startsAt: string;
	endsAt: string;
	running: boolean;
	ended: boolean;
}

export interface Challenge {
	id: string;
	period: string;
	text: string;
	metric: string;
	target: number;
	presas: number;
	xp: number;
	sangue: number;
	itemId: string | null;
	itemDays: number;
	title: string | null;
	startsAt: string | null;
	endsAt: string | null;
	active: boolean;
	sort: number;
	running: boolean;
	/** Está no rodízio de agora (diários e semanais revezam). */
	today: boolean;
}

/** Um banner da tela inicial do jogo. `image` é o id de um mapa (a capa dele). */
export interface NewsBanner {
	category: string;
	title: string;
	body: string;
	/** O id de um mapa (a capa dele) ou o caminho de uma imagem enviada ("/v1/imagens/…"). */
	image: string;
	cta: string;
	/** Para onde o botão leva: "jogar", "loja", "inventario", "missoes", "link" (abre `url` no navegador) ou "" (sem botão). */
	go: string;
	/** O endereço que "link" abre. */
	url?: string;
	on: boolean;
}

/** Uma notícia curta da tela inicial do jogo. */
export interface NewsStory {
	category: string;
	title: string;
	body: string;
	/** O id de um mapa (a capa dele) ou o caminho de uma imagem enviada ("/v1/imagens/…"). */
	image: string;
	date: string;
	/** Opcional: clicar no cartão abre este endereço no navegador. */
	url?: string;
	on: boolean;
}

export interface Settings {
	noticias: { banners: NewsBanner[]; noticias: NewsStory[] };
	manutencao: { on: boolean; message: string };
	versao_minima: { version: string };
	aviso: { text: string };
	bonus: { xp: number; presas: number; until: string | null };
	recompensas: { base: number; kill: number; assist: number; win: number; draw: number; mvp: number; starter: number };
	desafios: { daily: number; weekly: number };
	vitrine: { count: number; percent: number };
}

export interface Content {
	catalog: CatalogItem[];
	maps: GameMap[];
	promotions: Promotion[];
	challenges: Challenge[];
	settings: Settings;
	kinds: string[];
	metrics: string[];
	periods: string[];
	durations: number[];
	/** Os itens da vitrine de hoje (com desconto até o dia virar). */
	dailyItems: string[];
	/** Os modos que o jogo deixa escolher hoje. */
	releasedModes: string[];
}

export interface IpBlock {
	id: number;
	cidr: string;
	reason: string;
	source: string;
	createdAt: string;
	until: string | null;
	admin: string;
}

export interface AuditEntry {
	id: number;
	at: string;
	admin: string;
	action: string;
	target: string;
	detail: string;
	ip: string;
}

export interface FleetServer {
	id: string;
	address: string;
	port: number;
	players: number;
	capacity: number;
	lastSeen: string;
	matches: { matchKey: string; title: string; map: string; startedAt: string; players: number }[];
}

export interface Room {
	id: number;
	settings: { title?: string; map?: string; teamSize?: number; play?: number; minutes?: number };
	hasPassword: boolean;
	players: number;
	bots: number;
	capacity: number;
	state: string;
	host: string;
	/** A tag do dono: só o painel recebe (a lista de salas do jogo não leva a tag). */
	hostTag: number | null;
}

/** Um item da lista escolhida do sorteio, e por quantos dias ele vem (0 é para sempre). */
export interface LootEntry {
	id: string;
	days: number;
}

/**
 * A tabela da caixa de recompensa (a configuração "caixas"). Os pesos não
 * precisam somar 100: a chance é o peso sobre a soma. As listas de cinco
 * posições vão por raridade: 0 comum … 4 lendário.
 */
export interface LootConfig {
	perLevel: number;
	signup: number;
	weights: { cash: number; xp: number; rarity: number[] };
	/** [mínimo, máximo] do prêmio. */
	cash: [number, number];
	xp: [number, number];
	/** O Cash no lugar do item repetido (ou da raridade sem item). */
	compensation: number[];
	/** O prazo do item no sorteio automático (0 é para sempre). */
	days: number[];
	/** A garantia: a caixa de número N sem o prêmio é o prêmio. 0 desliga. */
	pity: { epic: number; legendary: number };
	/** null é o sorteio automático: tudo o que a loja vende. */
	items: LootEntry[] | null;
	/** A caixa de brinde de quem abre o jogo (o formulário das chances não a manda: o servidor a mantém). */
	gift?: LootGiftConfig;
}

/** O brinde: ligado ou não, todo dia ou uma vez por campanha (`key`), e os itens que podem sair. */
export interface LootGiftConfig {
	on: boolean;
	daily: boolean;
	key: string;
	items: LootEntry[];
}

/** Um item que pode sair agora, já conferido com o catálogo. */
export interface LootCandidate {
	id: string;
	rarity: number;
	days: number;
	minRank: number;
	consumable: boolean;
}

/** Quantas caixas saíram com cada prêmio no período. `kind`: "cash", "xp" ou "item". */
export interface LootCount {
	kind: string;
	rarity: number;
	count: number;
	/** A soma de Cash ou de XP; em "item", o Cash pago por repetidos. */
	amount: number;
}

export interface LootOpening {
	id: number;
	at: string;
	accountId: number;
	account: string;
	accountTag: number;
	kind: string;
	rarity: number;
	itemId: string | null;
	days: number;
	amount: number;
	/** O jogador já tinha o item para sempre: virou `amount` de Cash. */
	duplicate: boolean;
	/** Saiu pela garantia, não pela sorte. */
	pity: boolean;
	expiresAt: string | null;
}

/** O que GET /loot manda: a tabela, o que pode sair e o que saiu de verdade. */
export interface LootPanel {
	config: LootConfig;
	defaults: LootConfig;
	/** O item do catálogo que é a própria caixa. */
	boxId: string;
	/** O item do catálogo que é a caixa de brinde. */
	giftId: string;
	pool: LootCandidate[];
	/** O que o sorteio automático daria agora, mesmo com uma lista valendo (a prévia). */
	autoPool: LootCandidate[];
	/** As chances já normalizadas, na ordem: Cash, XP, comum … lendário. */
	chances: number[];
	waiting: number;
	days: number;
	counts: LootCount[];
	recent: LootOpening[];
}
