import { Plus, Search, X } from "lucide-react";
import { useEffect, useMemo, useState } from "react";
import { toast } from "sonner";
import { ItemArt } from "@/components/common";
import { Button } from "@/components/ui/button";
import { Card, CardBody, CardHeader } from "@/components/ui/card";
import { Input } from "@/components/ui/input";
import { Field } from "@/components/ui/label";
import { Select } from "@/components/ui/select";
import { api, messageOf } from "@/lib/api";
import { useRefresh } from "@/lib/queries";
import type { CatalogItem, LootEntry, LootGiftConfig, LootPanel } from "@/lib/types";

/**
 * O brinde de quem abre o jogo: uma caixa de brinde (o item "caixa_brinde")
 * que sorteia um dos itens escolhidos aqui. Grava só o campo `gift` da
 * configuração "caixas" — o servidor junta com o resto da tabela, então
 * salvar o brinde não mexe nas chances, e salvar as chances não mexe no brinde.
 */

const tierNames = ["Comum", "Incomum", "Raro", "Épico", "Lendário"];
const dayChoices = [1, 3, 7, 15, 30, 90, 0].map((days) => ({ value: String(days), label: days === 0 ? "Para sempre" : days === 1 ? "1 dia" : `${days} dias` }));
const defaultDays = [3, 3, 7, 15, 0];
const empty: LootGiftConfig = { on: false, daily: true, key: "brinde", items: [] };

export function GiftTab({ loot, catalog, canEdit }: { loot: LootPanel; catalog: CatalogItem[]; canEdit: boolean }) {
	const refresh = useRefresh();
	const saved = loot.config.gift ?? empty;
	const [gift, setGift] = useState<LootGiftConfig>(saved);
	const [query, setQuery] = useState("");
	const [saving, setSaving] = useState(false);
	const [failure, setFailure] = useState("");
	const savedText = JSON.stringify(saved);

	// O que o servidor guardou passa por cima do formulário só quando muda de verdade (depois de salvar).
	useEffect(() => setGift(JSON.parse(savedText)), [savedText]);

	const byId = useMemo(() => new Map(catalog.map((item) => [item.id, item])), [catalog]);
	const dirty = JSON.stringify(gift) !== savedText;
	// O que pode ir no brinde: ligado, que não vem com a conta e que não é uma caixa.
	const canGo = (item: CatalogItem) => item.enabled && !item.starter && item.id !== loot.boxId && item.id !== loot.giftId;
	const wanted = query.trim().toLowerCase();
	const candidates = catalog
		.filter((item) => canGo(item) && !gift.items.some((entry) => entry.id === item.id))
		.filter((item) => wanted === "" || item.name.toLowerCase().includes(wanted) || item.id.includes(wanted))
		.slice(0, 8);

	const setItems = (items: LootEntry[]) => setGift({ ...gift, items });

	async function save() {
		setSaving(true);
		setFailure("");
		try {
			await api.put("/settings/caixas", { gift });
			toast.success(gift.on ? "Brinde salvo. Quem abrir o jogo a partir de agora já recebe." : "Brinde salvo (desligado).");
			await refresh("loot", "content");
		} catch (e) {
			setFailure(messageOf(e));
			toast.error(messageOf(e));
		} finally {
			setSaving(false);
		}
	}

	return (
		<Card>
			<CardHeader
				title="Brinde ao abrir o jogo"
				description="Quem abre o jogo ganha uma caixa de brinde, e ela se abre na tela dele: sai um dos itens escolhidos aqui, todos com a mesma chance. Só sai o que a patente do jogador já usa e, de preferência, o que ele ainda não tem para sempre; se já tem todos, leva o Cash do item repetido (aba Chances e valores)."
			/>
			<CardBody className="flex flex-col gap-4">
				<div className="grid gap-3 sm:grid-cols-3">
					<Field label="Brinde">
						<Select
							value={gift.on ? "1" : "0"}
							onChange={(value) => setGift({ ...gift, on: value === "1" })}
							disabled={!canEdit}
							label="Brinde ligado ou desligado"
							options={[
								{ value: "0", label: "Desligado" },
								{ value: "1", label: "Ligado" },
							]}
						/>
					</Field>
					<Field label="Quando" hint={gift.daily ? "Uma caixa por dia, na primeira entrada do dia (o dia vira à meia-noite de Brasília)." : "Uma caixa só por conta. Mude o nome da campanha para dar de novo a todos."}>
						<Select
							value={gift.daily ? "dia" : "vez"}
							onChange={(value) => setGift({ ...gift, daily: value === "dia" })}
							disabled={!canEdit}
							label="Com que frequência"
							options={[
								{ value: "dia", label: "Todo dia" },
								{ value: "vez", label: "Uma vez (campanha)" },
							]}
						/>
					</Field>
					{!gift.daily && (
						<Field label="Nome da campanha">
							<Input value={gift.key} maxLength={40} disabled={!canEdit} onChange={(e) => setGift({ ...gift, key: e.target.value })} />
						</Field>
					)}
				</div>

				<div>
					<p className="mb-2 text-[13px] font-medium text-ink-2">Itens do brinde ({gift.items.length})</p>
					{gift.items.length === 0 && <p className="text-[13px] text-ink-3">Nenhum item escolhido. Sem item, o brinde não é entregue, mesmo ligado.</p>}
					<div className="flex flex-col divide-y divide-line">
						{gift.items.map((entry) => {
							const item = byId.get(entry.id);
							const live = !!item && canGo(item);
							return (
								<div key={entry.id} className="flex items-center gap-3 py-2">
									<ItemArt image={item?.image ?? ""} name="" rarity={item?.rarity ?? 0} dim={!live} className="h-11 w-[72px] shrink-0 rounded-sm" />
									<div className="min-w-0 flex-1">
										<p className="truncate font-medium">{item?.name ?? entry.id}</p>
										<p className="text-[12px] text-ink-3">
											{live ? `${tierNames[Math.min(4, Math.max(0, item.rarity))]} · nível mínimo ${item.minRank + 1}` : "Não pode sair: desligado, de série ou fora do catálogo"}
										</p>
									</div>
									{item?.consumable ? (
										<span className="w-36 text-[13px] text-ink-3">1 uso</span>
									) : (
										<div className="w-36">
											<Select
												value={String(entry.days)}
												onChange={(value) => setItems(gift.items.map((e) => (e.id === entry.id ? { ...e, days: Number(value) } : e)))}
												disabled={!canEdit}
												label={`Prazo de ${item?.name ?? entry.id}`}
												options={dayChoices.some((c) => c.value === String(entry.days)) ? dayChoices : [...dayChoices, { value: String(entry.days), label: `${entry.days} dias` }]}
											/>
										</div>
									)}
									{canEdit && (
										<Button size="icon" variant="ghost" aria-label={`Tirar ${item?.name ?? entry.id} do brinde`} onClick={() => setItems(gift.items.filter((e) => e.id !== entry.id))}>
											<X />
										</Button>
									)}
								</div>
							);
						})}
					</div>
				</div>

				{canEdit && (
					<div>
						<div className="relative mb-2 max-w-sm">
							<Search className="pointer-events-none absolute left-2.5 top-1/2 size-4 -translate-y-1/2 text-ink-3" />
							<Input className="pl-8" placeholder="Buscar item para o brinde" value={query} onChange={(e) => setQuery(e.target.value)} />
						</div>
						<div className="grid gap-2 sm:grid-cols-2">
							{candidates.map((item) => (
								<button
									key={item.id}
									type="button"
									className="flex items-center gap-3 rounded-md border border-line px-2 py-1.5 text-left hover:bg-surface-2"
									onClick={() => setItems([...gift.items, { id: item.id, days: item.consumable ? 0 : defaultDays[Math.min(4, Math.max(0, item.rarity))] }])}
								>
									<ItemArt image={item.image} name="" rarity={item.rarity} className="h-9 w-[60px] shrink-0 rounded-sm" />
									<span className="min-w-0 flex-1 truncate">{item.name}</span>
									<span className="text-[12px] text-ink-3">{tierNames[Math.min(4, Math.max(0, item.rarity))]}</span>
									<Plus className="size-4 text-ink-3" />
								</button>
							))}
						</div>
						{candidates.length === 0 && <p className="text-[13px] text-ink-3">Nenhum item com esse nome fora do brinde.</p>}
					</div>
				)}

				{canEdit && (
					<div className="flex flex-wrap items-center gap-3 border-t border-line pt-3">
						<Button variant="primary" disabled={!dirty || saving} onClick={save}>
							{saving ? "Salvando…" : "Salvar o brinde"}
						</Button>
						{dirty && (
							<Button variant="ghost" disabled={saving} onClick={() => setGift(saved)}>
								Desfazer
							</Button>
						)}
						{failure && <span className="text-[13px] text-danger">{failure}</span>}
					</div>
				)}
			</CardBody>
		</Card>
	);
}
