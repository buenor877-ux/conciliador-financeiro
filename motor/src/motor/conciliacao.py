"""Conciliação entre o extrato do banco e os lançamentos do financeiro.

Níveis (docs/02_requisitos.md, RF07):
- exato:    mesmo valor e mesma data;
- provável: mesmo valor, data com até N dias de diferença e descrições parecidas;
- pendente: sem par.

Cada movimento casa com no máximo um lançamento, e vice-versa.
Quando há mais de um candidato, vence o de descrição mais parecida e,
no empate, o de data mais próxima.
"""

from bisect import bisect_left, bisect_right
from dataclasses import dataclass, field
from datetime import date, timedelta
from typing import Any

import polars as pl
from rapidfuzz import fuzz

from motor.dinheiro import formatar
from motor.leitores import ler_extrato, ler_lancamentos
from motor.texto import normalizar

# Alerta de valor divergente: quantos lançamentos de valor próximo cada movimento examina.
MAXIMO_DE_VIZINHOS = 50


@dataclass(frozen=True)
class Regras:
    """Parâmetros da conciliação. Os valores padrão estão no RF07."""

    dias_tolerancia: int = 3
    similaridade_minima: float = 60.0
    dias_duplicidade: int = 5
    similaridade_duplicidade: float = 90.0
    diferenca_maxima_divergencia: float = 0.10  # 10% do valor


@dataclass
class Resultado:
    pares: list[dict[str, Any]]
    alertas: list[dict[str, Any]]
    total_extrato: int
    total_lancamentos: int
    pendentes_extrato: list[str] = field(default_factory=list)
    pendentes_lancamentos: list[str] = field(default_factory=list)
    movimentos: list[dict[str, Any]] = field(default_factory=list)
    lancamentos: list[dict[str, Any]] = field(default_factory=list)

    def resumo(self) -> dict[str, Any]:
        exatos = sum(1 for p in self.pares if p["nivel"] == "exato")
        provaveis = len(self.pares) - exatos
        taxa = (exatos + provaveis) / self.total_extrato if self.total_extrato else 0.0
        return {
            "movimentos_extrato": self.total_extrato,
            "lancamentos": self.total_lancamentos,
            "exatos": exatos,
            "provaveis": provaveis,
            "pendentes_extrato": len(self.pendentes_extrato),
            "pendentes_lancamentos": len(self.pendentes_lancamentos),
            "alertas": len(self.alertas),
            "taxa_automatica": round(taxa, 4),
        }

    def para_json(self) -> dict[str, Any]:
        """Resposta da API. Traz também as linhas lidas, para a API C# gravar no banco."""
        return {
            "resumo": self.resumo(),
            "pares": self.pares,
            "alertas": self.alertas,
            "movimentos": self.movimentos,
            "lancamentos": self.lancamentos,
        }


def conciliar(
    extrato: pl.DataFrame, lancamentos: pl.DataFrame, regras: Regras | None = None
) -> Resultado:
    """Concilia o extrato com os lançamentos e aponta as divergências."""
    regras = regras or Regras()
    e = _com_descricao_normalizada(extrato)
    lanc = _com_descricao_normalizada(lancamentos)

    exatos = _escolher(_candidatos(e, lanc, max_dias=0))
    e_rest, l_rest = _sem_pareados(e, lanc, exatos)

    provaveis = _escolher(
        _candidatos(e_rest, l_rest, max_dias=regras.dias_tolerancia).filter(
            pl.col("similaridade") >= regras.similaridade_minima
        )
    )
    e_pend, l_pend = _sem_pareados(e_rest, l_rest, provaveis)

    conciliados = e.filter(pl.col("id").is_in([p["id"] for p in exatos + provaveis]))
    alertas = _alertas(e_pend, l_pend, conciliados, regras)

    return Resultado(
        pares=[_par(p, "exato") for p in exatos] + [_par(p, "provavel") for p in provaveis],
        alertas=alertas,
        total_extrato=extrato.height,
        total_lancamentos=lancamentos.height,
        pendentes_extrato=e_pend["id"].to_list(),
        pendentes_lancamentos=l_pend["id"].to_list(),
        movimentos=_linhas(extrato),
        lancamentos=_linhas(lancamentos),
    )


def conciliar_arquivos(
    nome_extrato: str,
    extrato: bytes,
    nome_lancamentos: str,
    lancamentos: bytes,
    regras: Regras,
) -> dict[str, Any]:
    """Lê os dois arquivos e concilia. Usado pela rota HTTP e pela fila.

    Arquivo em formato inválido levanta ValueError (ArquivoInvalidoError é um ValueError).
    """
    return conciliar(
        ler_extrato(extrato, nome_extrato),
        ler_lancamentos(lancamentos, nome_lancamentos),
        regras,
    ).para_json()


# ---------------------------------------------------------------- pareamento


def _com_descricao_normalizada(tabela: pl.DataFrame) -> pl.DataFrame:
    return tabela.with_columns(
        pl.col("descricao").map_elements(normalizar, return_dtype=pl.String).alias("norm")
    )


def _similaridade(a: str, b: str) -> float:
    if not a or not b:
        return 0.0
    return float(fuzz.token_set_ratio(a, b))


def _com_similaridade(candidatos: pl.DataFrame) -> pl.DataFrame:
    notas = [
        _similaridade(a, b) for a, b in zip(candidatos["norm"], candidatos["norm_l"], strict=True)
    ]
    return candidatos.with_columns(pl.Series("similaridade", notas, dtype=pl.Float64))


def _com_dias(tabela: pl.DataFrame) -> pl.DataFrame:
    return tabela.with_columns(
        (pl.col("data_l") - pl.col("data")).dt.total_days().abs().alias("dias")
    )


def _candidatos(e: pl.DataFrame, lanc: pl.DataFrame, max_dias: int) -> pl.DataFrame:
    """Todos os pares possíveis com o mesmo valor e datas próximas."""
    pares = _com_dias(e.join(lanc, on="valor", how="inner", suffix="_l"))
    return _com_similaridade(pares.filter(pl.col("dias") <= max_dias))


def _escolher(candidatos: pl.DataFrame) -> list[dict[str, Any]]:
    """Escolha gulosa um-para-um: melhor similaridade primeiro, depois menor distância."""
    ordenados = candidatos.sort(
        ["similaridade", "dias", "id", "id_l"], descending=[True, False, False, False]
    )
    usados_e: set[str] = set()
    usados_l: set[str] = set()
    escolhidos = []
    for linha in ordenados.iter_rows(named=True):
        if linha["id"] in usados_e or linha["id_l"] in usados_l:
            continue
        usados_e.add(linha["id"])
        usados_l.add(linha["id_l"])
        escolhidos.append(linha)
    return escolhidos


def _sem_pareados(
    e: pl.DataFrame, lanc: pl.DataFrame, pares: list[dict[str, Any]]
) -> tuple[pl.DataFrame, pl.DataFrame]:
    ids_e = [p["id"] for p in pares]
    ids_l = [p["id_l"] for p in pares]
    return e.filter(~pl.col("id").is_in(ids_e)), lanc.filter(~pl.col("id").is_in(ids_l))


def _linhas(tabela: pl.DataFrame) -> list[dict[str, Any]]:
    return [
        {
            "id": linha["id"],
            "data": linha["data"].isoformat(),
            "valor": formatar(linha["valor"]),
            "descricao": linha["descricao"],
        }
        for linha in tabela.iter_rows(named=True)
    ]


def _par(linha: dict[str, Any], nivel: str) -> dict[str, Any]:
    return {
        "nivel": nivel,
        "extrato_id": linha["id"],
        "lancamento_id": linha["id_l"],
        "data_extrato": linha["data"].isoformat(),
        "data_lancamento": linha["data_l"].isoformat(),
        "valor": formatar(linha["valor"]),
        "descricao_extrato": linha["descricao"],
        "descricao_lancamento": linha["descricao_l"],
        "similaridade": round(linha["similaridade"], 1),
    }


# ---------------------------------------------------------------- alertas


def _alertas(
    e_pend: pl.DataFrame, l_pend: pl.DataFrame, conciliados: pl.DataFrame, regras: Regras
) -> list[dict[str, Any]]:
    divergentes = _divergencias_de_valor(e_pend, l_pend, regras)
    ids_e_div = {d["id"] for d in divergentes}
    ids_l_div = {d["id_l"] for d in divergentes}
    e_resto = e_pend.filter(~pl.col("id").is_in(ids_e_div))

    duplicados = _duplicidades(e_resto, conciliados, regras)
    ids_dup = {d["id"] for d in duplicados}

    alertas = [_alerta_divergencia(d) for d in divergentes]
    alertas += [_alerta_duplicidade(d) for d in duplicados]
    alertas += [
        _alerta_simples(
            linha, "sem_lancamento", "Movimento no extrato sem lançamento no financeiro."
        )
        for linha in e_resto.filter(~pl.col("id").is_in(ids_dup)).iter_rows(named=True)
    ]
    alertas += [
        _alerta_simples(linha, "sem_movimento", "Lançamento sem movimento no extrato: não ocorreu?")
        for linha in l_pend.filter(~pl.col("id").is_in(ids_l_div)).iter_rows(named=True)
    ]
    return alertas


def _divergencias_de_valor(
    e_pend: pl.DataFrame, l_pend: pl.DataFrame, regras: Regras
) -> list[dict[str, Any]]:
    """Mesmo pagamento (descrição parecida, data próxima) com valor diferente.

    Não cruza tudo com tudo: com arquivos grandes que quase não casam (ex.: o mês errado),
    isso seriam bilhões de linhas. Para cada movimento, olha só os lançamentos dentro da
    janela de dias e da margem de valor, e no máximo os de valor mais próximo.
    """
    por_data = _lancamentos_por_data(l_pend)
    candidatos = []
    for movimento in e_pend.iter_rows(named=True):
        for lancamento, dias in _vizinhos(movimento, por_data, regras):
            nota = _similaridade(movimento["norm"], lancamento["norm"])
            if nota >= regras.similaridade_minima:
                candidatos.append(
                    {
                        **movimento,
                        "id_l": lancamento["id"],
                        "valor_l": lancamento["valor"],
                        "dias": dias,
                        "similaridade": nota,
                    }
                )
    return _escolher(pl.DataFrame(candidatos)) if candidatos else []


def _lancamentos_por_data(l_pend: pl.DataFrame) -> dict[date, tuple[list[int], list[dict]]]:
    """Para cada data: os valores em ordem crescente e as linhas na mesma ordem."""
    por_data: dict[date, tuple[list[int], list[dict]]] = {}
    for linha in l_pend.sort(["valor", "id"]).iter_rows(named=True):
        valores, linhas = por_data.setdefault(linha["data"], ([], []))
        valores.append(linha["valor"])
        linhas.append(linha)
    return por_data


def _vizinhos(
    movimento: dict[str, Any],
    por_data: dict[date, tuple[list[int], list[dict]]],
    regras: Regras,
) -> list[tuple[dict[str, Any], int]]:
    """Lançamentos perto em data e em valor (diferente), do valor mais próximo ao mais distante."""
    valor = movimento["valor"]
    margem = regras.diferenca_maxima_divergencia
    # |valor - v| <= |v| * margem  ->  v fica entre valor/(1+margem) e valor/(1-margem)
    minimo, maximo = sorted((valor / (1 + margem), valor / (1 - margem)))
    achados = []
    for deslocamento in range(-regras.dias_tolerancia, regras.dias_tolerancia + 1):
        data = movimento["data"] + timedelta(days=deslocamento)
        if data not in por_data:
            continue
        valores, linhas = por_data[data]
        for linha in linhas[bisect_left(valores, minimo - 1) : bisect_right(valores, maximo + 1)]:
            diferenca = abs(valor - linha["valor"])
            if diferenca and diferenca <= abs(linha["valor"]) * margem:
                achados.append((linha, abs(deslocamento), diferenca))
    achados.sort(key=lambda a: (a[2], a[1], a[0]["id"]))
    return [(linha, dias) for linha, dias, _ in achados[:MAXIMO_DE_VIZINHOS]]


def _duplicidades(
    e_resto: pl.DataFrame, conciliados: pl.DataFrame, regras: Regras
) -> list[dict[str, Any]]:
    """Movimento pendente igual a outro já conciliado: possível pagamento em dobro."""
    if e_resto.is_empty() or conciliados.is_empty():
        return []
    candidatos = _candidatos(e_resto, conciliados, max_dias=regras.dias_duplicidade).filter(
        (pl.col("similaridade") >= regras.similaridade_duplicidade) & (pl.col("valor") < 0)
    )
    return _escolher(candidatos)


def _alerta_divergencia(d: dict[str, Any]) -> dict[str, Any]:
    diferenca = formatar(d["valor"] - d["valor_l"])
    return {
        "tipo": "valor_divergente",
        "mensagem": f"Valor no extrato difere do lançamento em {diferenca}.",
        "extrato_id": d["id"],
        "lancamento_id": d["id_l"],
        "data": d["data"].isoformat(),
        "valor": formatar(d["valor"]),
        "valor_lancamento": formatar(d["valor_l"]),
        "descricao": d["descricao"],
    }


def _alerta_duplicidade(d: dict[str, Any]) -> dict[str, Any]:
    return {
        "tipo": "duplicidade",
        "mensagem": "Possível pagamento em duplicidade: igual ao movimento já conciliado "
        f"{d['id_l']}.",
        "extrato_id": d["id"],
        "lancamento_id": None,
        "data": d["data"].isoformat(),
        "valor": formatar(d["valor"]),
        "descricao": d["descricao"],
    }


def _alerta_simples(linha: dict[str, Any], tipo: str, mensagem: str) -> dict[str, Any]:
    eh_extrato = tipo == "sem_lancamento"
    return {
        "tipo": tipo,
        "mensagem": mensagem,
        "extrato_id": linha["id"] if eh_extrato else None,
        "lancamento_id": None if eh_extrato else linha["id"],
        "data": linha["data"].isoformat(),
        "valor": formatar(linha["valor"]),
        "descricao": linha["descricao"],
    }
