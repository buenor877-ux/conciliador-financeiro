"""A demonstração on-line (demo/app.py) abre e mostra o resultado do motor."""

from pathlib import Path

import pytest
from streamlit.testing.v1 import AppTest

APP = Path(__file__).resolve().parents[2] / "demo" / "app.py"


@pytest.mark.parametrize("banco", ["Banco Aurora", "Banco Horizonte", "Banco Litoral"])
def test_demo_mostra_o_resultado_de_cada_banco(banco):
    app = AppTest.from_file(str(APP), default_timeout=60).run()

    app.button_group[0].set_value(banco).run()

    assert not app.exception
    assert [m.label for m in app.metric][0] == "Conciliados na hora"
    assert int(app.metric[0].value) > 50
    alertas, pares = (tabela.value for tabela in app.dataframe)
    assert len(alertas) == int(app.metric[3].value)
    assert len(pares) > 50
