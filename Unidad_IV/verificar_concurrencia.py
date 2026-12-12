"""Unidad IV. Desde la raíz: python Unidad_IV/verificar_concurrencia.py

Requiere Python 3.10+, pyodbc, controlador ODBC 17 y SQL Server LocalDB.
Por defecto usa una base temporal con los scripts de ANDISA y el caso de saldos
de los apuntes. --bantec usa además la BANTEC local recién cargada y deja allí
las dos transferencias confirmadas. Solo admite los saldos iniciales de clase.
"""

import argparse
import re
from concurrent.futures import ThreadPoolExecutor
from contextlib import closing, contextmanager
from pathlib import Path
from time import monotonic, sleep
from uuid import uuid4

import pyodbc

CARPETA = Path(__file__).resolve().parent
INICIAL = [0, 300, 120, 250]
PRIMERA = [80, 220, 120, 250]
FINAL = [200, 220, 0, 250]
pyodbc.pooling = False  # Las dos desconexiones de los apuntes deben cerrar la sesión.


@contextmanager
def conectar(base):
    cadena = (r"DRIVER={ODBC Driver 17 for SQL Server};SERVER=(localdb)\MSSQLLocalDB;"
              f"DATABASE={base};Trusted_Connection=yes")
    with closing(pyodbc.connect(cadena, autocommit=True, timeout=45)) as cn:
        cn.timeout = 20
        cn.execute("SET NOCOUNT ON; SET DATEFORMAT ymd; SET LOCK_TIMEOUT 12000;")
        yield cn


def comprobar(valor, esperado):
    if valor != esperado:
        raise AssertionError(f"Se esperaba {esperado}, se obtuvo {valor}")


@contextmanager
def base_temporal():
    nombre = "Practica_U4_" + uuid4().hex
    with conectar("master") as admin:
        admin.execute(f"CREATE DATABASE [{nombre}]")
        try:
            yield nombre
        finally:
            admin.execute(f"DROP DATABASE [{nombre}]")


def preparar_andisa(cn):
    for archivo in ("tablas", "triggers", "vistas", "procedural", "inserts"):
        texto = (CARPETA.parent / f"ANDISA_{archivo}.sql").read_text(encoding="utf-8-sig")
        if archivo == "tablas":
            # Omitir la cabecera que crea y selecciona la ANDISA real.
            texto = texto[texto.index("CREATE TABLE clientes"):]
        for lote in re.split(r"(?im)^\s*GO\s*$", texto):
            if lote.strip():
                cursor = cn.execute(lote)
                while cursor.nextset():
                    pass


def preparar_saldos(cn):
    cn.execute("""
        CREATE TABLE dbo.cuentasaldo (numcta char(12) PRIMARY KEY, saldo money NOT NULL);
        INSERT dbo.cuentasaldo VALUES ('100',0),('101',300),('102',120),('103',250);
    """)


def esperar_bloqueo(a, id_b):
    limite = monotonic() + 6
    while monotonic() < limite:
        espera = a.execute("""
            SELECT blocking_session_id, session_id, wait_type
            FROM sys.dm_exec_requests
            WHERE session_id = ? AND blocking_session_id = @@SPID
              AND wait_type LIKE 'LCK[_]M[_]%'
        """, id_b).fetchone()
        if espera:
            print(f"  Sesión A {espera[0]} bloquea a B {espera[1]} | {espera[2]}")
            return
        sleep(0.05)
    raise TimeoutError("No se observó la espera de B por un bloqueo de A.")


def ejecutar_en_paralelo(a, b, operacion_b, cierre):
    id_b = b.execute("SELECT @@SPID").fetchval()
    with ThreadPoolExecutor(max_workers=1) as equipo:
        pendiente = equipo.submit(operacion_b)
        try:
            esperar_bloqueo(a, id_b)
            a.execute(cierre)
        finally:
            a.execute("IF @@TRANCOUNT > 0 ROLLBACK;")
        return pendiente.result(timeout=15)


def leer_ejemplos():
    texto = (CARPETA / "BANTEC_ejemplos.sql").read_text(encoding="utf-8")
    bloques = re.split(r"(?m)^-- \[(\w+)\].*$", texto)
    return dict(zip(bloques[1::2], bloques[2::2]))


def ejercicios_bantec(base):
    sql = leer_ejemplos()

    def saldos(cn, paso, esperado, consulta="saldos"):
        filas = cn.execute(sql[consulta]).fetchall()
        comprobar([r.cuenta for r in filas], ["100", "101", "102", "103"])
        valores = [r.saldo for r in filas]
        comprobar(valores, esperado)
        print(f"  {paso:<26}", *(f"{x:7.2f}" for x in valores), f"| total {sum(valores):.2f}")

    print("4.2 · BANTEC                   100     101     102     103")
    with conectar(base) as a:
        if base != "BANTEC":
            preparar_saldos(a)
        comprobar(a.execute("SELECT is_read_committed_snapshot_on FROM sys.databases WHERE name=DB_NAME()").fetchval(), False)
        saldos(a, "Inicio", INICIAL)
        a.execute(sql["confirmar_80"])
        saldos(a, "COMMIT de 80", PRIMERA)

        for paso, esperado in [("atomicidad", FINAL), ("consistencia", [200, 220, 120, 250])]:
            with conectar(base) as prueba:
                prueba.execute(sql[paso])
                saldos(prueba, paso + " sin confirmar", esperado)
                comprobar(prueba.execute("SELECT @@TRANCOUNT").fetchval(), 1)
            saldos(a, "Tras desconexión", PRIMERA)

        with conectar(base) as b:
            a.execute(sql["aislamiento"])
            saldos(a, "A antes de COMMIT", FINAL)
            ejecutar_en_paralelo(a, b, lambda: saldos(b, "B después de COMMIT", FINAL, "lectura"),
                                 sql["durabilidad"])
            saldos(a, "A después de COMMIT", FINAL)
    with conectar(base) as nueva:
        saldos(nueva, "Nueva conexión", FINAL)


def rentar(cn, vehiculo, pago):
    cn.execute("""
        EXEC dbo.REGISTRAR_RENTA 1, 1, 101, ?, '20261211', '20261213', ?
    """, vehiculo, pago)


def verificar_estado(cn, vehiculo, esperado):
    fila = cn.execute("""
        SELECT e.estatus, e.saldo_pendiente,
            (SELECT COUNT(*) FROM dbo.contratos_renta WHERE numeco = e.numeco),
            (SELECT COUNT(*) FROM dbo.movimientos_renta m JOIN dbo.contratos_renta c
                ON c.numcontrato = m.numcontrato WHERE c.numeco = e.numeco),
            (SELECT COUNT(*) FROM dbo.auditoria_cambios WHERE referencia LIKE '% Eco ' + e.numeco)
        FROM dbo.vehiculo_estado e WHERE e.numeco = ?
    """, vehiculo).fetchone()
    comprobar(tuple(fila), esperado)
    print(f"  {vehiculo} | {fila[0]} | saldo {fila[1]:.2f} | contratos {fila[2]} | movimientos {fila[3]} | auditoría {fila[4]}")


def ejercicios_andisa(base):
    print("4.3 · ANDISA en una copia de pruebas")
    with conectar(base) as a, conectar(base) as b:
        # Forzar un fallo después del alta del contrato y del cargo.
        try:
            rentar(a, "ECO-01", 1101)
        except pyodbc.Error as error:
            if "ck_vehiculo_estado_saldo" not in str(error):
                raise
            print("  Pago excesivo rechazado por ck_vehiculo_estado_saldo")
        else:
            raise AssertionError("Se aceptó un pago que excedía el cargo.")
        comprobar(a.execute("SELECT @@TRANCOUNT").fetchval(), 0)
        verificar_estado(b, "ECO-01", ("D", 0, 0, 0, 0))

        # Bloquear la misma unidad en dos sesiones y resolver con los dos finales.
        for vehiculo, cierre in [("ECO-01", "COMMIT"), ("ECO-02", "ROLLBACK")]:
            a.execute("BEGIN TRANSACTION")
            rentar(a, vehiculo, 250)
            comprobar(a.execute("SELECT @@TRANCOUNT").fetchval(), 1)
            try:
                ejecutar_en_paralelo(a, b, lambda: rentar(b, vehiculo, 100), cierre)
            except pyodbc.Error as error:
                if cierre != "COMMIT" or "NO ESTA DISPONIBLE" not in str(error):
                    raise
                print("  A confirma, B recibe el rechazo por indisponibilidad")
            else:
                comprobar(cierre, "ROLLBACK")
                print("  A revierte, B completa la renta")
            comprobar(b.execute("SELECT @@TRANCOUNT").fetchval(), 0)
            saldo = 850 if cierre == "COMMIT" else 1400
            verificar_estado(b, vehiculo, ("R", saldo, 1, 2, 1))

        # Un rechazo recuperable debe respetar los cambios previos del llamador.
        a.execute("BEGIN TRANSACTION")
        a.execute("UPDATE dbo.vehiculo_estado SET estatus='M' WHERE numeco='ECO-03'")
        try:
            rentar(a, "ECO-01", 0)
        except pyodbc.Error as error:
            if "NO ESTA DISPONIBLE" not in str(error):
                raise
        else:
            raise AssertionError("Se permitió rentar de nuevo la misma unidad.")
        comprobar(a.execute("SELECT XACT_STATE()").fetchval(), 1)
        verificar_estado(a, "ECO-03", ("M", 0, 0, 0, 0))
        a.execute("ROLLBACK")
        verificar_estado(b, "ECO-03", ("D", 0, 0, 0, 0))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--bantec", action="store_true",
                        help="Confirmar los ejercicios de clase en la BANTEC local con sus saldos iniciales.")
    opciones = parser.parse_args()
    with base_temporal() as temporal:
        with conectar(temporal) as cn:
            preparar_andisa(cn)
        ejercicios_andisa(temporal)
        ejercicios_bantec("BANTEC" if opciones.bantec else temporal)
