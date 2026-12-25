// Ausschnitt aus dml_provider_factory.h der ONNX Runtime 1.24 (MIT), nur was hier gebraucht wird
#pragma once
struct OrtDmlApi { OrtStatusPtr (ORT_API_CALL *SessionOptionsAppendExecutionProvider_DML)(OrtSessionOptions*, int); OrtStatusPtr (ORT_API_CALL *SessionOptionsAppendExecutionProvider_DML1)(OrtSessionOptions*, IDMLDevice*, ID3D12CommandQueue*); };
