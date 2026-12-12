from pathlib import Path
import pyodbc,re,uuid
base='Practica_U5_'+uuid.uuid4().hex
pyodbc.pooling=False
def connect(db):
    return pyodbc.connect(r'DRIVER={ODBC Driver 17 for SQL Server};SERVER=(localdb)\MSSQLLocalDB;DATABASE='+db+';Trusted_Connection=yes;',autocommit=True)
def batches(cn,text):
    for part in re.split(r'(?im)^\s*GO\s*$',text):
        if part.strip():
            cur=cn.execute(part)
            while cur.nextset():pass
def replace_db(text):
    return re.sub(r'(?i)\bBantec\b',base,text)
def rows(cn,sql,*params):return [tuple(x) for x in cn.execute(sql,*params).fetchall()]
def check_error(cn,sql,marker,*params):
    try:cn.execute(sql,*params)
    except pyodbc.Error as e:
        if marker not in str(e):raise
        print('RECHAZO',marker)
    else:raise AssertionError('Se aceptó: '+sql)
try:
    with connect('master') as a:a.execute('CREATE DATABASE ['+base+']')
    with connect(base) as a:
        p=Path.home()/'Downloads'
        batches(a,replace_db((p/'BanTec (Metadatos).sql').read_text(encoding='utf-8-sig')))
        batches(a,replace_db((p/'BanTec (Datos).sql').read_text(encoding='utf-8-sig')))
        instalacion=replace_db(Path('Unidad_V/BANTEC_procedural.sql').read_text(encoding='utf8'))
        batches(a,instalacion)
        batches(a,instalacion)
        print('TRIGGERS',rows(a,"SELECT name FROM sys.triggers WHERE parent_class=1 ORDER BY name"))
        print('SALDOS INICIALES',rows(a,'SELECT RTRIM(numcta),saldo FROM cuentasaldo ORDER BY numcta'))
        a.execute("""DECLARE @id INT=NULL;EXEC GUARDAR_CLIENTE @id OUTPUT,'PRUEBA','U5','ANA','1990-01-01','F','TEST','','';SELECT @id""")
        id=rows(a,"SELECT clave FROM clientes WHERE appaterno='PRUEBA'")[0][0]
        print('CLIENTE',id)
        check_error(a,"DECLARE @id INT=NULL,@fecha SMALLDATETIME=DATEADD(YEAR,-17,GETDATE());EXEC GUARDAR_CLIENTE @id OUTPUT,'MENOR','','X',@fecha,'M','X'",'18 años')
        check_error(a,"DECLARE @id INT=NULL;EXEC GUARDAR_CLIENTE @id OUTPUT,'GENERO','','X','1990-01-01','X','X'",'F o M')
        a.execute("DECLARE @fecha SMALLDATETIME=DATEADD(YEAR,-18,CONVERT(DATE,GETDATE()));EXEC GUARDAR_CLIENTE ?, 'PRUEBA','U5','ANA',@fecha,'F','TEST2','',''",id)
        print('ACEPTADO exactamente 18 años')
        a.execute("EXEC GUARDAR_CLIENTE ?, 'PRUEBA','U5','ANA','1990-01-01','F','TEST2','',''",id)
        a.execute("EXEC ABRIR_CUENTA '200',?,1045",id)
        print('CUENTA NUEVA',rows(a,"SELECT RTRIM(c.numcta),s.saldo FROM cuentas c JOIN cuentasaldo s ON c.numcta=s.numcta WHERE c.numcta='200'"))
        check_error(a,"EXEC ABRIR_CUENTA '201',?,1045",'ya tiene una cuenta',id)
        a.execute("EXEC DEPOSITAR '200',100")
        a.execute("EXEC RETIRAR '200',30")
        check_error(a,"EXEC RETIRAR '200',1000",'saldo insuficiente')
        a.execute("EXEC TRANSFERIR_REGISTRANDO '200','100',25")
        print('SALDOS OPERADOS',rows(a,"SELECT RTRIM(numcta),saldo FROM cuentasaldo WHERE numcta IN ('100','200') ORDER BY numcta"))
        print('MOVIMIENTOS',rows(a,"SELECT RTRIM(numcta),tipomov,monto FROM movimientos WHERE numcta='200' ORDER BY numtran"))
        check_error(a,"DELETE FROM cuentas WHERE numcta='200'",'90 días')
        a.execute("UPDATE cuentas SET fechaap=DATEADD(DAY,-91,GETDATE()) WHERE numcta='200'")
        check_error(a,"DELETE FROM cuentas WHERE numcta='200'",'saldo cero')
        a.execute("UPDATE cuentasaldo SET saldo=0 WHERE numcta='200'")
        check_error(a,"DELETE FROM cuentas WHERE numcta='200'",'no debe tener movimientos')
        a.execute("DECLARE @id INT=NULL;EXEC GUARDAR_CLIENTE @id OUTPUT,'BAJA','','LUIS','1985-01-01','M','TEST'")
        a.execute("EXEC ABRIR_CUENTA '300',6,1045")
        a.execute("UPDATE cuentas SET fechaap=DATEADD(DAY,-90,GETDATE()) WHERE numcta='300'")
        a.execute("DELETE FROM cuentas WHERE numcta='300'")
        print('BAJA',rows(a,"SELECT RTRIM(numcta),cliente,numsuc,fechaap,fechabaja FROM cuentas_baja"))
        print('CUENTA BORRADA',rows(a,"SELECT * FROM cuentas WHERE numcta='300'"))
        print('CUENTA SALDO BORRADA',rows(a,"SELECT * FROM cuentasaldo WHERE numcta='300'"))
finally:
    with connect('master') as a:
        a.execute('ALTER DATABASE ['+base+'] SET SINGLE_USER WITH ROLLBACK IMMEDIATE')
        a.execute('DROP DATABASE IF EXISTS ['+base+']')
