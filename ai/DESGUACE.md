# AI - DESGUACE DE IAs (armado por pedazos)

AI se construye como un desguace naval: se toman IAs terminadas
con licencias permisivas, se desguazan en pedazos (motor, pesos,
tokenizer, voz, imagen, agentes) y cada pedazo se suelda en el pack.
Regla de oro: si la licencia no permite redistribuir, el pedazo se
descarga en la PC del jefe y no viaja en el zip.

## LOS FIERROS DEL DESGUACE (por licencia)

### Apache 2.0 (se puede tomar todo, hasta comercial)
- Mistral-7B-Instruct / Mixtral-8x7B / Mistral-Small: pesos MoE e
  instruct. Pedazos: pesos GGUF, tokenizer, plantillas de chat.
- Qwen3 (0.6B / 4B / 8B / 30B-A3B): la familia HYPER MIND. Pedazos:
  pesos, tokenizer, receta MoE (A3B = 3B activos).
- FLUX.1-schnell: generacion de imagenes. Pedazo: el ESTUDIO rapido
  (OJO: FLUX.1-dev NO, es non-commercial; solo schnell).
- Phi-3 / Phi-4 (Microsoft): MIT en la practica del desguace;
  verificar model card. Pedazo: razonador chico para el WARDEN.
- DeepSeek-R1 (distill): MIT. Pedazo: cadena de pensamiento larga.
- vLLM: servidor de inferencia. Pedazo alternativo al llama-server
  si algun dia se necesita batch masivo.
- llamafile (Mozilla): un solo exe con el modelo adentro. Pedazo:
  modo "todo en uno" del PORTABLE.

### MIT (idem Apache, mas simple)
- llama.cpp + ggml: EL MOTOR. Pedazos: llama-server, llama-cli,
  cuantizador. Es el chasis de todo el pack.
- Whisper: voz a texto. Pedazo: futuro "llm escuchar".
- Ollama: gestor de modelos. Pedazo: inspiracion de llm pull.
- Cline / Continue (cliente IDE): pedazo de referencia del vscode.

### Otras permisivas (leer letra chica antes de despachar)
- KoboldCpp: AGPL-3.0. El exe viaja aparte y se auto-descarga en la
  PC del jefe; el pack no redistribuye el binario.
- SDXL (CreativeML OpenRAIL++): usar con el respeto del use
  restrictions; pesos descargados en la PC, no en el zip.
- Gemma (Google): terminos propios; apto uso local, revisar antes
  de redistribuir pesos.
- Coqui XTTS: CPML non-commercial; solo para el taller local.

## PEDAZOS YA SUELDADOS EN EL LLMPACK
1. Motor: llama.cpp (MIT) - llama-server en 8080, KoboldCpp en 5001
2. Modelos: familia Mistral/Qwen Apache 2.0 (presets, tope 30 GB)
3. Bots: C# 5 propio (cero dependencias, csc.exe de fabrica)
4. Vision: ESTUDIO imagen (FLUX.1-schnell / SDXL en la PC)
5. Memoria: engrama + memoria eidetica (codigo propio)
6. Pensamiento: RED 4D + DATA MASTER novenaria (propio)
7. Interfaz: PORTABLE + GUI + VS Code (Continue/Cline)
8. Voz: Whisper MIT (reservado para proximo pedazo)
9. Desguace: este documento (el inventario del taller)

## COMO DESGUZAR UNA IA NUEVA (protocolo)
1. Leer la LICENSE del repo y la model card de los pesos.
2. Si es Apache/MIT: pedazo libre, se puede despachar en el zip.
3. Si es AGPL/non-commercial/terms propios: se auto-descarga en la
   PC del jefe (llm pull) y el pack solo lleva el altavoz.
4. Registrar el fierro en este archivo con su licencia y pedazo.
5. Nunca subir a HF nada arriba de 30 GB (tope del pack).
