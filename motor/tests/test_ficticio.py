from collections import Counter
from pathlib import Path

import pytest

from motor.conciliacao import conciliar
from motor.ficticio import (
    BANCOS,
    RAIZ_DO_REPOSITORIO,
    GeradorDeMes,
    gerar_grande,
    gerar_tudo,
    main,
    pasta_segura,
)
from motor.leitores import ler_extrato, ler_lancamentos


@pytest.mark.parametrize("numero", range(len(BANCOS)))
def test_motor_acerta_o_gabarito(numero):
    mes = GeradorDeMes(BANCOS[numero], 2026 + numero).gerar()
    extrato, lancamentos = mes.tabelas()

    resultado = conciliar(extrato, lancamentos)

    # meta da visão: 80% ou mais conciliado automaticamente
    assert resultado.resumo()["taxa_automatica"] >= 0.80
    # todo par encontrado é o par verdadeiro
    verdadeiros = mes.pares_verdadeiros()
    errados = [p for p in resultado.pares if verdadeiros.get(p["extrato_id"]) != p["lancamento_id"]]
    assert errados == []
    # todos os problemas colocados de propósito foram encontrados
    tipos = Counter(a["tipo"] for a in resultado.alertas)
    assert tipos["duplicidade"] == mes.gabarito.duplicidades
    assert tipos["sem_lancamento"] == mes.gabarito.tarifas
    assert tipos["sem_movimento"] == mes.gabarito.nao_ocorridos
    assert tipos["valor_divergente"] == mes.gabarito.divergentes


def test_mesma_semente_gera_os_mesmos_dados():
    a = GeradorDeMes(BANCOS[0], 7).gerar().tabelas()[0]
    b = GeradorDeMes(BANCOS[0], 7).gerar().tabelas()[0]
    assert a.equals(b)


def test_arquivos_gerados_sao_lidos_pelo_motor(tmp_path: Path):
    gerar_tudo(tmp_path)

    for banco in BANCOS:
        nome_extrato = f"extrato_{banco.arquivo}.{banco.formato}"
        extrato = ler_extrato((tmp_path / nome_extrato).read_bytes(), nome_extrato)
        nome_lanc = f"lancamentos_{banco.arquivo}.xlsx"
        lancamentos = ler_lancamentos((tmp_path / nome_lanc).read_bytes(), nome_lanc)
        assert conciliar(extrato, lancamentos).resumo()["taxa_automatica"] >= 0.80


def test_linha_de_comando(tmp_path: Path, monkeypatch, capsys):
    monkeypatch.setattr("sys.argv", ["ficticio", "--saida", str(tmp_path), "--semente", "1"])
    main()
    assert len(list(tmp_path.iterdir())) == 6
    assert "banco_aurora" in capsys.readouterr().out


def test_pasta_segura_aceita_o_repositorio_e_recusa_fora(tmp_path: Path):
    assert (
        pasta_segura(RAIZ_DO_REPOSITORIO / "dados_exemplo")
        == (RAIZ_DO_REPOSITORIO / "dados_exemplo").resolve()
    )
    assert pasta_segura(tmp_path) == tmp_path.resolve()
    with pytest.raises(ValueError, match="fora do projeto"):
        pasta_segura(RAIZ_DO_REPOSITORIO.parent / "outro_lugar")


def test_par_grande_para_testar_a_fila(tmp_path: Path):
    gabarito = gerar_grande(tmp_path, 300)

    extrato = ler_extrato((tmp_path / "extrato_grande.csv").read_bytes(), "extrato_grande.csv")
    lancamentos = ler_lancamentos(
        (tmp_path / "lancamentos_grande.xlsx").read_bytes(), "lancamentos_grande.xlsx"
    )

    assert extrato.height >= 300
    assert lancamentos.height >= 300
    assert gabarito.tarifas == 4


def test_linha_de_comando_gera_o_par_grande(tmp_path: Path, monkeypatch):
    monkeypatch.setattr("sys.argv", ["ficticio", "--saida", str(tmp_path), "--grande", "100"])

    main()

    assert (tmp_path / "grande" / "extrato_grande.csv").exists()
