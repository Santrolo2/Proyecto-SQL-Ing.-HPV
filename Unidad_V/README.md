# Unidad V: procedimientos de BANTEC

[`BANTEC_procedural.sql`](BANTEC_procedural.sql) es una práctica independiente de ANDISA. Define procedimientos para clientes, apertura de cuentas, depósitos, retiros y transferencias, además de lógica de baja de cuentas.

## Dependencias

Necesita la base `BANTEC` creada previamente con los archivos de metadatos y datos de clase, que **no están incluidos en este repositorio**. El script espera que existan, entre otros, las tablas `clientes`, `sucursales`, `cuentas`, `cuentasaldo` y `movimientos`, y los triggers originales `TR_CUENTAS1` y `TR_MOVIMIENTOS2`. Si faltan, no se puede instalar esta unidad por sí sola.

El script modifica triggers, restricciones de claves foráneas e índices de `BANTEC`. Ejecútalo sólo en la base de práctica prevista, después de conservar una copia de los datos si necesitas recuperarlos:

```powershell
sqlcmd -S "(localdb)\MSSQLLocalDB" -d BANTEC -E -b -f 65001 -i Unidad_V\BANTEC_procedural.sql
```

No es un requisito para la consola o Forms de ANDISA. El verificador automatizado de esta unidad fue retirado.
