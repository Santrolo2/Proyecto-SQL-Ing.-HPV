-- Unidad IV, 4.2. En SSMS seleccione un bloque por vez en la ventana indicada.
-- Cada ventana se conecta a BANTEC. Los dos cierres simulan una desconexión.
-- Para ejecutar la secuencia completa use verificar_concurrencia.py con pyodbc.
-- El primer bloque evita aplicar toda la práctica de una vez desde SSMS.
THROW 51000, 'Seleccione un bloque por vez y siga las instrucciones de cada sesion.', 1;

-- [saldos] Sesión actual. Consultar antes y después de cada operación.
SELECT RTRIM(numcta) AS cuenta, saldo
FROM dbo.cuentasaldo ORDER BY numcta;

-- [confirmar_80] Primera transferencia. Cuenta 101 a 100.
BEGIN TRANSACTION;
UPDATE dbo.cuentasaldo SET saldo = saldo + 80 WHERE numcta = '100';
UPDATE dbo.cuentasaldo SET saldo = saldo - 80 WHERE numcta = '101';
COMMIT TRANSACTION;

-- [atomicidad] Ejecutar en una nueva ventana y consultar allí los saldos.
-- Después cerrar la conexión sin confirmar y consultar desde otra ventana.
BEGIN TRANSACTION;
UPDATE dbo.cuentasaldo SET saldo = saldo + 120 WHERE numcta = '100';
UPDATE dbo.cuentasaldo SET saldo = saldo - 120 WHERE numcta = '102';

-- [consistencia] Repetir la desconexión después de abonar solo al destino.
-- Comprobar los saldos primero en esta sesión y luego en otra tras el cierre.
BEGIN TRANSACTION;
UPDATE dbo.cuentasaldo SET saldo = saldo + 120 WHERE numcta = '100';

-- [aislamiento] Ventana A. Dejar la transacción abierta.
BEGIN TRANSACTION;
UPDATE dbo.cuentasaldo SET saldo = saldo + 120 WHERE numcta = '100';
UPDATE dbo.cuentasaldo SET saldo = saldo - 120 WHERE numcta = '102';

-- [lectura] Ventana B. Con READ_COMMITTED_SNAPSHOT desactivado, queda en espera.
SET TRANSACTION ISOLATION LEVEL READ COMMITTED;
SELECT RTRIM(numcta) AS cuenta, saldo
FROM dbo.cuentasaldo ORDER BY numcta;

-- [durabilidad] Ventana A. Consultar los saldos en A, en B y en una conexión nueva.
COMMIT TRANSACTION;
