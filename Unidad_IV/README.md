# Unidad IV: ejemplos de transacciones BANTEC

[`BANTEC_ejemplos.sql`](BANTEC_ejemplos.sql) contiene bloques manuales para observar atomicidad, consistencia, aislamiento y durabilidad en SQL Server. Es material de práctica de BANTEC; no forma parte de la instalación ni de la ejecución de ANDISA.

Para usarlo se necesita una base `BANTEC` ya creada con las tablas y datos de clase, en particular `dbo.cuentasaldo`. Esos archivos base no están incluidos aquí.

Abre el archivo en SQL Server Management Studio, conecta cada ventana a `BANTEC` y **selecciona un bloque identificado entre corchetes cada vez**. El `THROW` inicial impide ejecutar todo el archivo por accidente. Algunos bloques dejan una transacción abierta deliberadamente y requieren otra ventana o cerrar la conexión, según el comentario de cada bloque. No ejecutes la práctica sobre datos que deban conservarse.

La prueba automatizada de concurrencia de ANDISA fue retirada. El procedimiento actual de renta está en [`3_ANDISA_vistas_procedimientos.sql`](../3_ANDISA_vistas_procedimientos.sql).
