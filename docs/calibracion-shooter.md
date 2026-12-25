# Perfil de calibración para shooters

Procedimiento repetible para ajustar un DualShock 4 o un DualSense. Todo se hace desde el panel.

Los valores son un **punto de partida razonado**, no óptimos universales: dependen de tu mando, tu mano y el juego.
La sección 6 explica cómo comprobar con datos si un cambio te ayuda.

## 1. Calibrar los sticks

Página *Medir* → elige el stick → *Empezar calibración*.

1. **Ocho sueltas.** Empuja a fondo y suelta de golpe, cada vez hacia un lado distinto. Un stick no vuelve siempre
   al mismo punto; esa variación, y no solo el temblor en reposo, es lo que causa la deriva.
2. **Dos vueltas por el borde.** El sector que menos llega fija el límite exterior.

| Valor | Cómo se calcula | Por qué |
|---|---|---|
| Centro | Punto medio de todos los reposos | Corregirlo permite una zona muerta más pequeña sin deriva |
| Zona muerta interna | Variación máxima + 1,5 % (mínimo 2 %) | La menor que cubre todos los reposos medidos |
| Límite exterior | 98 % del sector que menos llega | Garantiza velocidad máxima en todas las direcciones |

Si avisa de que el stick está gastado (variación mayor del 12 %), límpialo o cámbialo: ningún ajuste recupera esa precisión.

Repite la calibración cada mes, o si la mira se mueve sola. Cada mando tiene su propio centro: usa un perfil por mando.

## 2. Crear el perfil

Página *Perfiles* → *Crear perfil shooter*. Hereda tu calibración y no cambia el perfil anterior.

| Ajuste | Valor | Motivo |
|---|---|---|
| Curva del stick derecho | Escalonada, fuerza 0.35 | Ganancia constante y baja hasta el 70 % del recorrido, y rápida al final para girar |
| Curva del stick izquierdo | Lineal | El movimiento no necesita precisión fina |
| Anti-zona muerta | 8 % | Se ajusta por juego (sección 3) |
| Suavizado | Reposo 4, reacción 20 | Menos retraso que el de fábrica, a cambio de filtrar menos temblor |
| Gatillo R2 | 5 % a 35 % | Menos recorrido hasta disparar |
| Gatillo L2 | 5 % a 50 % | Igual, para apuntar |
| ADS: stick | 65 % | Más control sobre blancos lejanos |
| ADS: giroscopio | 50 % (opcional) | Baja ganancia para corregir con la muñeca |
| ADS: transición | 80 ms | Evita el tirón al entrar y salir |
| Ayudas de puntería | 80 / 50 / 50 % | Frenado, trazo recto y corrección fina (ver abajo) |

**Ayudas de puntería** (*Mando* → *Puntería*)

- **Frenado al soltar:** la mira se detiene en cuanto sueltas el stick, sin esperar a que el muelle vuelva ni rebotar.
- **Trazo recto:** quita el temblor del eje que no usas. No cambia los movimientos a más de unos 19° del eje.
- **Corrección fina:** si cambias de sentido porque te pasaste, la vuelta sale más lenta durante unos 0,4 s.

Solo reducen o limpian lo que hace tu pulgar: nunca mueven la mira por su cuenta ni leen el juego. La ayuda de puntería del
juego la decide el juego y no se puede aumentar desde el mando. Si notas que la mira frena cuando no quieres, baja
*Frenado* o *Corrección fina*. Compara con y sin ayudas en el campo de tiro.

**Qué curva elegir**

- **Lineal:** si el juego ya aplica su propia curva.
- **Dinámica:** responde pronto al salir del centro y se calma en el medio. Útil para seguir blancos en movimiento.
- **Escalonada:** la más predecible. Útil para microajustes y giros amplios.

Pon la curva del juego en *Lineal* si usas una de aquí. Dos curvas a la vez se combinan y el resultado es difícil de aprender.

## 3. Ajustar al juego

1. En el juego, baja la zona muerta al mínimo y pon la curva en lineal.
2. Si no puedes bajarla a cero, sube la **anti-zona muerta** de 2 en 2 % hasta que la mira reaccione al toque más leve.
   Si se mueve sola, baja 2 %. El mínimo entra en rampa, así que no notarás un salto.
3. Deja el multiplicador de sensibilidad al apuntar del juego en 1.00 y usa el de esta aplicación, o al revés. Nunca los dos.

## 4. Giroscopio

- Marca *Giroscopio de baja ganancia al apuntar* al crear el perfil. Solo actúa mientras mantienes L2.
- Deja el mando quieto un segundo antes de empezar para que se calibre.
- Usa el stick para llegar cerca del blanco y la muñeca para el último ajuste.
- Si la mira va al revés, usa las casillas de invertir en *Giroscopio*.

## 5. Botones: no soltar la mira

Cada vez que el pulgar derecho va a ✕, ○, □ o △, deja de apuntar. Conviene mover fuera del pulgar lo que se usa **mientras disparas**.

| Distribución | Cambio | Qué ganas | Qué cuesta |
|---|---|---|---|
| Táctico | ○ ↔ R3 | Agacharte o deslizarte sin soltar el stick | El golpe pasa a ○; apretar R3 puede mover un poco la mira |
| Táctico + salto en L1 | Además, ✕ ↔ L1 | Saltar con el índice | La acción de L1 (a menudo, granada táctica) pasa a ✕ |

Suponen la distribución habitual: ✕ saltar, ○ agacharse, R3 golpe. Si el juego permite cambiar los botones, hazlo allí:
los iconos en pantalla coincidirán. Cuenta con varios días de adaptación antes de juzgar el cambio.

Para la mano: apoya el índice en L1/R1 y el corazón en L2/R2 solo si te resulta cómodo, y para si notas dolor u hormigueo.

## 6. Protocolo de prueba

### En la aplicación

*Medir* → *Campo de tiro*. Son 20 blancos, siempre los mismos: 10 cercanos (microajuste) y 10 lejanos (giro).

| Métrica | Qué mide |
|---|---|
| Adquisición | Mediana del tiempo hasta entrar en el blanco y quedarte 0,25 s |
| Dispersión | Error medio al centro durante 0,75 s (100 % = el borde del blanco) |
| Variación | Cuánto cambian tus tiempos entre blancos del mismo tipo (cercanos o lejanos) |
| Pasadas | Veces por blanco que entras y te pasas de largo |
| Fallados | Blancos sin adquirir en 4 s |

1. Pon la misma zona muerta simulada que tiene tu juego y no la cambies.
2. Calienta con una sesión y no la tengas en cuenta.
3. Haz **3 sesiones con el perfil A y 3 con el B, alternando** (A, B, A, B, A, B). Si haces todas las de A primero,
   la práctica favorece a B.
4. Entre A y B cambia **un solo ajuste**.
5. Para medir la capa ADS, mantén L2 durante toda la sesión, siempre igual en A y en B.

Quédate con el cambio solo si mejora más de lo que varían tus propias sesiones. Una diferencia del 3 al 5 % suele ser ruido.

| Si ves esto | Prueba |
|---|---|
| Muchas pasadas | Bajar la sensibilidad ADS un 5 %, o más fuerza en la curva escalonada |
| Adquisición lenta y pocas pasadas | Subir la sensibilidad ADS un 5 % |
| Dispersión alta con pocas pasadas | Revisar la anti-zona muerta; probar el giroscopio |
| Variación alta | No cambiar nada: falta práctica con el perfil actual |

### En el campo de tiro del juego

La prueba de la aplicación no incluye retroceso ni asistencia de puntería, así que confirma el resultado en el juego:

1. Misma arma, mismos accesorios, misma distancia (por ejemplo, 20 m) y un blanco fijo.
2. **Dispersión:** 5 cargadores contra una pared. Captura la pantalla y mide el ancho del grupo de impactos.
3. **Adquisición:** graba a 60 fps, pasa 10 veces de un blanco a otro y cuenta los fotogramas hasta el primer impacto (1 fotograma ≈ 17 ms).
4. **Consistencia:** anota los 10 valores. Resta el menor al mayor; menos es mejor.
5. Repite otro día antes de decidir.

## 7. Guardar y repetir

Exporta el perfil en *Perfiles*. El archivo contiene todos los ajustes, incluida la calibración. En otro mando,
impórtalo y repite solo la sección 1.

Revisa las reglas de cada juego en línea sobre remapeo, macros y programas externos.
