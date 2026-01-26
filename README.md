# RAG Books 
This project is a .NET 8 application that processes and indexes content from markdown files for retrieval-augmented generation (RAG) scenarios. It uses semantic embeddings to convert text chunks into vector representations and stores them in a vector database for efficient search and retrieval. The ContentIndexer service reads markdown files, splits them into manageable chunks, generates embeddings using an AI model, and upserts these into a vector store. The project leverages Microsoft Semantic Kernel, OpenAI, and logging for processing and monitoring.

# Key features
Key features of this project:

- **Content Chunking:** Reads markdown files and splits them into manageable text chunks using semantic-aware chunking.
- **AI Embedding Generation:** Uses an AI embedding generator to convert each text chunk into a vector representation.
- **Vector Store Integration:** Stores the generated embeddings and associated metadata in a vector database for efficient retrieval.
- **Retry Logic:** Handles rate limiting from the embedding service with automatic retries and delay.
- **Logging:** Provides detailed logging for monitoring processing steps, chunk counts, and error handling.
- **Extensible Design:** Uses dependency injection for vector store, embedding generator, and logger, making it easy to extend or swap components.

Please use users/neelesh branch

Frontend repository: https://github.com/blessedneelesh/rag-books-fe

<img width="1886" height="1038" alt="backendAPI" src="https://github.com/user-attachments/assets/29e6c2a0-7f64-43c3-a76c-6e840db115e9" />

<img width="1911" height="1068" alt="FrontendUI" src="https://github.com/user-attachments/assets/474ce59f-cd22-4367-981b-8fbd91625000" />

<img width="1905" height="1046" alt="FrontendAnswer" src="https://github.com/user-attachments/assets/3767b9b2-d9c8-4af2-b5ce-4c107d35ff32" />

<img width="1912" height="1088" alt="ChunkDetail" src="https://github.com/user-attachments/assets/af2a283c-2bef-4dfa-8c4e-a46006993859" />

<img width="1918" height="1087" alt="qdrant" src="https://github.com/user-attachments/assets/e78af8c2-b386-4a1e-b859-a1afb08a2930" />
