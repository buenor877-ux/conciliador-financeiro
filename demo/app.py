"""Demonstração on-line do motor de conciliação, com os dados fictícios do projeto.

Roda sem banco, sem login e sem chave: só o motor, lendo os arquivos de dados_exemplo/.
Não há envio de arquivo de propósito, para ninguém colocar dados reais aqui (RNF04).

Para abrir:  streamlit run demo/app.py
"""

import sys
from pathlib import Path

import streamlit as st

RAIZ = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(RAIZ / "motor" / "src"))

from motor.conciliacao import Regras, conciliar_arquivos  # noqa: E402

BANCOS = {
    "Banco Aurora": ("banco_aurora", "ofx"),
    "Banco Horizonte": ("banco_horizonte", "ofx"),
    "Banco Litoral": ("banco_litoral", "csv"),
}
NIVEIS = {"exato": "Exato", "provavel": "Provável"}
ALERTAS = {
    "duplicidade": "Duplicidade",
    "sem_lancamento": "Sem lançamento",
    "sem_movimento": "Não ocorreu no banco",
    "valor_divergente": "Valor divergente",
}


@st.cache_data(max_entries=48)
def conciliar_exemplo(banco: str, dias: int, similaridade: int) -> dict:
    arquivo, formato = BANCOS[banco]
    extrato = RAIZ / "dados_exemplo" / f"extrato_{arquivo}.{formato}"
    planilha = RAIZ / "dados_exemplo" / f"lancamentos_{arquivo}.xlsx"
    return conciliar_arquivos(
        extrato.name,
        extrato.read_bytes(),
        planilha.name,
        planilha.read_bytes(),
        Regras(dias_tolerancia=dias, similaridade_minima=similaridade),
    )


def reais(valor) -> str:
    texto = f"{float(valor):,.2f}"
    return "R$ " + texto.replace(",", "_").replace(".", ",").replace("_", ".")


def data(texto) -> str:
    ano, mes, dia = str(texto).split("-")
    return f"{dia}/{mes}/{ano}"


st.set_page_config(page_title="Conciliador Financeiro", page_icon=":material/balance:")

st.title("Conciliador financeiro")
st.markdown(
    "Confere o **extrato do banco** contra os **lançamentos do financeiro** e aponta o que não bate. "
    "Esta página roda só o motor de conciliação, com dados fictícios."
)

banco = st.segmented_control("Banco de exemplo", list(BANCOS), default="Banco Aurora")
colunas = st.columns(2)
dias = colunas[0].slider("Diferença de dias aceita", 0, 15, 3)
similaridade = colunas[1].slider("Semelhança mínima das descrições (%)", 0, 100, 60)

resultado = conciliar_exemplo(banco or "Banco Aurora", dias, similaridade)
resumo = resultado["resumo"]
movimentos = {linha["id"]: linha for linha in resultado["movimentos"]}
lancamentos = {linha["id"]: linha for linha in resultado["lancamentos"]}

with st.container(horizontal=True):
    st.metric("Conciliados na hora", resumo["exatos"], border=True)
    st.metric("A confirmar", resumo["provaveis"], border=True)
    st.metric("Sem par no extrato", resumo["pendentes_extrato"], border=True)
    st.metric("Alertas", resumo["alertas"], border=True)

st.subheader("Alertas")
st.dataframe(
    [
        {
            "Tipo": ALERTAS[a["tipo"]],
            "Data": data(a["data"]),
            "Descrição": a["descricao"],
            "Valor": reais(a["valor"]),
        }
        for a in resultado["alertas"]
    ],
    hide_index=True,
    alt="Divergências encontradas",
)

st.subheader("Pares encontrados")
st.dataframe(
    [
        {
            "Nível": NIVEIS[par["nivel"]],
            "No extrato": movimentos[par["extrato_id"]]["descricao"],
            "No financeiro": lancamentos[par["lancamento_id"]]["descricao"],
            "Valor": reais(movimentos[par["extrato_id"]]["valor"]),
        }
        for par in resultado["pares"]
    ],
    hide_index=True,
    alt="Linhas do extrato com o lançamento correspondente",
)

st.divider()
st.caption(
    "O sistema completo tem login, empresas, fila, relatórios, painéis e assistente com IA: "
    "[código no GitHub](https://github.com/buenor877-ux/conciliador-financeiro)."
)
