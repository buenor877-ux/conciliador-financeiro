"""Marco 9: os extratos de exemplo saem sem nenhum dado pessoal visível."""

import re
from pathlib import Path

import pytest

from motor.anonimizar import novo_mascarador
from motor.ficticio import BANCOS, GeradorDeMes
from motor.leitores import ler_extrato, ler_lancamentos

PASTA = Path(__file__).resolve().parents[2] / "dados_exemplo"
SEMENTE = 2026
CPF = re.compile(r"\d{3}\.\d{3}\.\d{3}-\d{2}")
# Partes de nome que não identificam ninguém.
LIGACOES = {
    "de",
    "da",
    "do",
    "das",
    "dos",
    "e",
    "ltda",
    "ltda.",
    "s.a.",
    "s/a",
    "me",
    "ei",
    "filhos",
    "sr.",
    "sra.",
    "dr.",
    "dra.",
    "srta.",
    "-",
}


def pessoas_do_mes(numero: int) -> set[str]:
    """Refaz o mês com a mesma semente, anotando os nomes que o gerador sorteou."""
    mes = GeradorDeMes(BANCOS[numero], SEMENTE + numero)
    nomes: list[str] = []
    for metodo in ("name", "company"):
        original = getattr(mes.fake, metodo)

        def anotar(original=original):
            nome = original()
            nomes.append(nome)
            return nome

        setattr(mes.fake, metodo, anotar)
    mes.gerar()
    palavras = (palavra.strip(",").lower() for nome in nomes for palavra in nome.split())
    return {palavra for palavra in palavras if len(palavra) > 1 and palavra not in LIGACOES}


def descricoes(banco) -> list[str]:
    arquivo = PASTA / f"extrato_{banco.arquivo}.{banco.formato}"
    planilha = PASTA / f"lancamentos_{banco.arquivo}.xlsx"
    extrato = ler_extrato(arquivo.read_bytes(), arquivo.name)
    lancamentos = ler_lancamentos(planilha.read_bytes(), planilha.name)
    return extrato["descricao"].to_list() + lancamentos["descricao"].to_list()


@pytest.mark.parametrize("numero", range(len(BANCOS)), ids=[b.arquivo for b in BANCOS])
def test_exemplos_saem_sem_dado_pessoal(numero):
    originais = descricoes(BANCOS[numero])
    mascarador = novo_mascarador()

    protegidos = mascarador.mascarar_todos(originais)

    tudo = " | ".join(protegidos)
    palavras = set(re.findall(r"[\w'.]+", re.sub(r"\[[A-Z]+_\d+\]", " ", tudo).lower()))
    assert any(CPF.search(texto) for texto in originais), "o exemplo deveria ter CPF"
    assert not CPF.search(tudo)
    assert not pessoas_do_mes(numero) & {p.rstrip(".") for p in palavras}
    # Nada se perde: com o mapa de etiquetas, o texto volta igual.
    assert [mascarador.restaurar(texto) for texto in protegidos] == originais


def test_despesas_continuam_legiveis():
    protegidos = novo_mascarador().mascarar_todos(["TARIFA PACOTE SERVICOS", "IOF"])

    assert protegidos == ["TARIFA PACOTE SERVICOS", "IOF"]
